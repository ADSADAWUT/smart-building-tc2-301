-- PostgreSQL Schema for Smart Building TC2-301 (Group 3 - backend_G3)

CREATE TABLE IF NOT EXISTS admins (
    id INTEGER PRIMARY KEY,
    pass TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS users (
    id INTEGER PRIMARY KEY,
    pass TEXT NOT NULL
);

-- ตารางเก็บสถานะแอร์ทั้ง 4 ตัวในห้อง TC2-301 (อยู่กึ่งกลางระหว่างเสา ช่วงที่ 2-5)
CREATE TABLE IF NOT EXISTS ac_units (
    id INTEGER PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    is_on BOOLEAN NOT NULL DEFAULT true,
    temp_c NUMERIC(4,1) NOT NULL DEFAULT 25.0,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

INSERT INTO ac_units (id, name, is_on, temp_c) VALUES
    (1, 'แอร์ตัวที่ 1 (ช่องเสา 2)', true, 25.0),
    (2, 'แอร์ตัวที่ 2 (ช่องเสา 3)', true, 25.0),
    (3, 'แอร์ตัวที่ 3 (ช่องเสา 4)', true, 25.0),
    (4, 'แอร์ตัวที่ 4 (ช่องเสา 5)', true, 25.0)
ON CONFLICT (id) DO NOTHING;

-- ตารางเก็บสถานะหลอดไฟเพดาน 6 โซน (โซนละ 3 บล็อกไฟ = รวม 18 ดวง)
CREATE TABLE IF NOT EXISTS light_units (
    id INTEGER PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    is_on BOOLEAN NOT NULL DEFAULT true,
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

INSERT INTO light_units (id, name, is_on) VALUES
    (1, 'หลอดไฟ โซน 1 (หน้ากระดาน)', true),
    (2, 'หลอดไฟ โซน 2 (ช่วงหน้า)', true),
    (3, 'หลอดไฟ โซน 3 (กลางหน้า)', true),
    (4, 'หลอดไฟ โซน 4 (กลางหลัง)', true),
    (5, 'หลอดไฟ โซน 5 (ช่วงหลัง)', true),
    (6, 'หลอดไฟ โซน 6 (ท้ายห้อง)', true)
ON CONFLICT (id) DO NOTHING;
