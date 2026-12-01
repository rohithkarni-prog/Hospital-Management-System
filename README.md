# Hospital Management System (C# + MySQL)

A beginner-friendly ASP.NET Core web application with a responsive browser UI and a MySQL database.

## Requirements
- .NET 10 SDK
- MySQL Server 8.x
- Visual Studio 2026 (ASP.NET and web development workload) or VS Code
- Internet connection for the Bootstrap CDN on the UI

## Setup
1. Install .NET 10 SDK and MySQL Server.
2. Open MySQL Workbench and run the complete `database.sql` script.
3. Open `appsettings.json` and replace `YOUR_MYSQL_PASSWORD` with your MySQL root password. You can create a separate database user instead of using root.
4. Open a terminal in this project folder and run:
   ```bash
   dotnet restore
   dotnet run
   ```
5. Open the local URL printed in the terminal (usually `https://localhost:7xxx` or `http://localhost:5xxx`).

## Demo administrator login
- Username: `admin`
- Password: `Admin@123`

Change the demo password and improve the authentication implementation before using this outside a classroom/demo environment.

## How to use
- Sign in.
- Dashboard shows counts for patients, doctors, appointments, bills and medicines.
- Use the left navigation to open each module.
- Select **Add record**, enter the values and save.
- Use Edit/Delete for maintenance and the search box to filter displayed records.
- For appointments and bills, enter existing Patient ID / Doctor ID values. The sample SQL inserts patient ID 1 and doctor ID 1.

## Project structure
- `Program.cs`: API endpoints, session login, MySQL operations.
- `wwwroot/index.html`: responsive frontend and CRUD forms.
- `database.sql`: database, tables, foreign keys, demo admin and sample records.
- `appsettings.json`: MySQL connection string.
- `HospitalManagementSystem.csproj`: .NET project and MySqlConnector dependency.

## Important notes
- This is an educational starter project, not a production hospital information system.
- It uses a simple SHA-256 demo password check and in-memory sessions. Production systems should use ASP.NET Core Identity or a modern password hashing algorithm, HTTPS, CSRF protections, role-based access, audit logs, backups, and strict validation.
- Keep patient information fictional for demonstrations. Do not use real patient data in a student demo.
- If you get a MySQL connection error, verify the server is running, the database script was executed, and the connection string is correct.
