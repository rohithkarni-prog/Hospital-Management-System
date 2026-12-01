using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromMinutes(30);
});
builder.Services.AddSingleton<HospitalDb>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseSession();

app.MapPost("/api/login", async (HttpContext ctx, HospitalDb db) =>
{
    var body = await JsonSerializer.DeserializeAsync<LoginRequest>(ctx.Request.Body,
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    if (body is null || string.IsNullOrWhiteSpace(body.Username) || string.IsNullOrWhiteSpace(body.Password))
        return Results.BadRequest(new { message = "Enter username and password." });

    await using var con = await db.OpenAsync();
    await using var cmd = new MySqlCommand("SELECT password_hash FROM admins WHERE username=@u LIMIT 1", con);
    cmd.Parameters.AddWithValue("@u", body.Username.Trim());
    var result = await cmd.ExecuteScalarAsync();
    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body.Password)));
    if (result is null || result == DBNull.Value ||
        !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(hash),
            Encoding.UTF8.GetBytes(Convert.ToString(result) ?? "")))
        return Results.Unauthorized();

    ctx.Session.SetString("admin", body.Username.Trim());
    return Results.Ok(new { message = "Login successful", username = body.Username.Trim() });
});

app.MapPost("/api/logout", (HttpContext ctx) =>
{
    ctx.Session.Clear();
    return Results.Ok(new { message = "Logged out" });
});

app.MapGet("/api/me", (HttpContext ctx) =>
    ctx.Session.GetString("admin") is string name
        ? Results.Ok(new { username = name })
        : Results.Unauthorized());

app.MapGet("/api/dashboard", async (HttpContext ctx, HospitalDb db) =>
{
    if (!IsLoggedIn(ctx)) return Results.Unauthorized();
    var counts = new Dictionary<string, int>();
    await using var con = await db.OpenAsync();
    foreach (var table in new[] { "patients", "doctors", "appointments", "bills", "medicines" })
    {
        await using var cmd = new MySqlCommand($"SELECT COUNT(*) FROM `{table}`", con);
        counts[table] = Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }
    return Results.Ok(counts);
});

// All identifiers are selected from this server-side allow-list. Values are parameterized.
var definitions = new Dictionary<string, EntityDefinition>(StringComparer.OrdinalIgnoreCase)
{
    ["patients"] = new("patients", new[] { "full_name", "age", "gender", "phone", "email", "address", "blood_group" }),
    ["doctors"] = new("doctors", new[] { "full_name", "specialization", "phone", "email", "consultation_fee" }),
    ["appointments"] = new("appointments", new[] { "patient_id", "doctor_id", "appointment_date", "status", "reason" }),
    ["medicines"] = new("medicines", new[] { "medicine_name", "category", "quantity", "unit_price", "expiry_date" }),
    ["bills"] = new("bills", new[] { "patient_id", "appointment_id", "amount", "payment_status", "payment_method", "bill_date" })
};

app.MapGet("/api/{entity}", async (string entity, HttpContext ctx, HospitalDb db) =>
{
    if (!IsLoggedIn(ctx)) return Results.Unauthorized();
    if (!definitions.TryGetValue(entity, out var def)) return Results.NotFound();
    await using var con = await db.OpenAsync();
    var sql = entity.Equals("appointments", StringComparison.OrdinalIgnoreCase)
        ? @"SELECT a.*, p.full_name AS patient_name, d.full_name AS doctor_name
            FROM appointments a JOIN patients p ON p.id=a.patient_id
            JOIN doctors d ON d.id=a.doctor_id ORDER BY a.id DESC"
        : entity.Equals("bills", StringComparison.OrdinalIgnoreCase)
        ? @"SELECT b.*, p.full_name AS patient_name FROM bills b
            JOIN patients p ON p.id=b.patient_id ORDER BY b.id DESC"
        : $"SELECT * FROM `{def.Table}` ORDER BY id DESC";
    await using var cmd = new MySqlCommand(sql, con);
    await using var reader = await cmd.ExecuteReaderAsync();
    var rows = new List<Dictionary<string, object?>>();
    while (await reader.ReadAsync())
    {
        var row = new Dictionary<string, object?>();
        for (int i = 0; i < reader.FieldCount; i++)
            row[reader.GetName(i)] = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
        rows.Add(row);
    }
    return Results.Ok(rows);
});

app.MapPost("/api/{entity}", async (string entity, HttpContext ctx, HospitalDb db) =>
{
    if (!IsLoggedIn(ctx)) return Results.Unauthorized();
    if (!definitions.TryGetValue(entity, out var def)) return Results.NotFound();
    var data = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(ctx.Request.Body,
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    if (data is null) return Results.BadRequest(new { message = "No data supplied." });
    var fields = def.Fields.Where(f => data.ContainsKey(f)).ToArray();
    if (fields.Length == 0) return Results.BadRequest(new { message = "Enter the required details." });
    await using var con = await db.OpenAsync();
    var names = string.Join(",", fields.Select(f => $"`{f}`"));
    var parameters = string.Join(",", fields.Select((f, i) => $"@p{i}"));
    await using var cmd = new MySqlCommand($"INSERT INTO `{def.Table}` ({names}) VALUES ({parameters})", con);
    AddValues(cmd, fields, data);
    await cmd.ExecuteNonQueryAsync();
    return Results.Ok(new { message = "Record added successfully", id = cmd.LastInsertedId });
});

app.MapPut("/api/{entity}/{id:int}", async (string entity, int id, HttpContext ctx, HospitalDb db) =>
{
    if (!IsLoggedIn(ctx)) return Results.Unauthorized();
    if (!definitions.TryGetValue(entity, out var def)) return Results.NotFound();
    var data = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(ctx.Request.Body,
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    if (data is null) return Results.BadRequest();
    var fields = def.Fields.Where(f => data.ContainsKey(f)).ToArray();
    if (fields.Length == 0) return Results.BadRequest(new { message = "No editable fields supplied." });
    var sets = string.Join(",", fields.Select((f, i) => $"`{f}`=@p{i}"));
    await using var con = await db.OpenAsync();
    await using var cmd = new MySqlCommand($"UPDATE `{def.Table}` SET {sets} WHERE id=@id", con);
    AddValues(cmd, fields, data);
    cmd.Parameters.AddWithValue("@id", id);
    var changed = await cmd.ExecuteNonQueryAsync();
    return changed == 0 ? Results.NotFound() : Results.Ok(new { message = "Record updated" });
});

app.MapDelete("/api/{entity}/{id:int}", async (string entity, int id, HttpContext ctx, HospitalDb db) =>
{
    if (!IsLoggedIn(ctx)) return Results.Unauthorized();
    if (!definitions.TryGetValue(entity, out var def)) return Results.NotFound();
    await using var con = await db.OpenAsync();
    await using var cmd = new MySqlCommand($"DELETE FROM `{def.Table}` WHERE id=@id", con);
    cmd.Parameters.AddWithValue("@id", id);
    var changed = await cmd.ExecuteNonQueryAsync();
    return changed == 0 ? Results.NotFound() : Results.Ok(new { message = "Record deleted" });
});

app.Run();

static bool IsLoggedIn(HttpContext ctx) => ctx.Session.GetString("admin") is not null;

static void AddValues(MySqlCommand cmd, string[] fields, Dictionary<string, JsonElement> data)
{
    for (int i = 0; i < fields.Length; i++)
    {
        var value = data[fields[i]];
        object? converted = value.ValueKind switch
        {
            JsonValueKind.Null => DBNull.Value,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number when value.TryGetInt64(out var n) => n,
            JsonValueKind.Number => value.GetDecimal(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => value.ToString()
        };
        cmd.Parameters.AddWithValue($"@p{i}", converted ?? DBNull.Value);
    }
}

record LoginRequest(string Username, string Password);
record EntityDefinition(string Table, string[] Fields);

sealed class HospitalDb(IConfiguration configuration)
{
    private readonly string _connectionString =
        configuration.GetConnectionString("HospitalDb")
        ?? throw new InvalidOperationException("HospitalDb connection string is missing.");

    public async Task<MySqlConnection> OpenAsync()
    {
        var con = new MySqlConnection(_connectionString);
        await con.OpenAsync();
        return con;
    }
}
