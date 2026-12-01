CREATE DATABASE IF NOT EXISTS hospital_management
  CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE hospital_management;

CREATE TABLE IF NOT EXISTS admins (
  id INT AUTO_INCREMENT PRIMARY KEY,
  username VARCHAR(50) NOT NULL UNIQUE,
  password_hash CHAR(64) NOT NULL
);

-- Default login: admin / Admin@123
-- SHA-256 hash is checked by the C# login endpoint.
INSERT INTO admins(username, password_hash)
VALUES ('admin', UPPER(SHA2('Admin@123', 256)))
ON DUPLICATE KEY UPDATE username=username;

CREATE TABLE IF NOT EXISTS patients (
  id INT AUTO_INCREMENT PRIMARY KEY,
  full_name VARCHAR(120) NOT NULL,
  age INT NOT NULL,
  gender VARCHAR(20) NOT NULL,
  phone VARCHAR(20),
  email VARCHAR(120),
  address TEXT,
  blood_group VARCHAR(5),
  created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS doctors (
  id INT AUTO_INCREMENT PRIMARY KEY,
  full_name VARCHAR(120) NOT NULL,
  specialization VARCHAR(100) NOT NULL,
  phone VARCHAR(20),
  email VARCHAR(120),
  consultation_fee DECIMAL(10,2) NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS appointments (
  id INT AUTO_INCREMENT PRIMARY KEY,
  patient_id INT NOT NULL,
  doctor_id INT NOT NULL,
  appointment_date DATETIME NOT NULL,
  status ENUM('Scheduled','Completed','Cancelled') NOT NULL DEFAULT 'Scheduled',
  reason VARCHAR(255),
  CONSTRAINT fk_appointment_patient FOREIGN KEY(patient_id) REFERENCES patients(id),
  CONSTRAINT fk_appointment_doctor FOREIGN KEY(doctor_id) REFERENCES doctors(id)
);

CREATE TABLE IF NOT EXISTS medicines (
  id INT AUTO_INCREMENT PRIMARY KEY,
  medicine_name VARCHAR(120) NOT NULL,
  category VARCHAR(80),
  quantity INT NOT NULL DEFAULT 0,
  unit_price DECIMAL(10,2) NOT NULL DEFAULT 0,
  expiry_date DATE
);

CREATE TABLE IF NOT EXISTS bills (
  id INT AUTO_INCREMENT PRIMARY KEY,
  patient_id INT NOT NULL,
  appointment_id INT NULL,
  amount DECIMAL(10,2) NOT NULL,
  payment_status ENUM('Pending','Paid','Partially Paid') NOT NULL DEFAULT 'Pending',
  payment_method VARCHAR(40),
  bill_date DATE NOT NULL,
  CONSTRAINT fk_bill_patient FOREIGN KEY(patient_id) REFERENCES patients(id),
  CONSTRAINT fk_bill_appointment FOREIGN KEY(appointment_id) REFERENCES appointments(id)
);

-- Optional sample records. Remove this section if you want an empty database.
INSERT INTO patients(full_name, age, gender, phone, email, address, blood_group)
VALUES ('Sample Patient', 32, 'Female', '9876543210', 'patient@example.com', 'Hyderabad', 'O+');

INSERT INTO doctors(full_name, specialization, phone, email, consultation_fee)
VALUES ('Dr. Sample Kumar', 'General Physician', '9876501234', 'doctor@example.com', 500.00);

INSERT INTO appointments(patient_id, doctor_id, appointment_date, status, reason)
VALUES (1, 1, DATE_ADD(NOW(), INTERVAL 1 DAY), 'Scheduled', 'General check-up');

INSERT INTO medicines(medicine_name, category, quantity, unit_price, expiry_date)
VALUES ('Paracetamol 500mg', 'Tablet', 100, 2.50, '2027-12-31');

INSERT INTO bills(patient_id, appointment_id, amount, payment_status, payment_method, bill_date)
VALUES (1, 1, 500.00, 'Pending', 'Cash', CURDATE());
