SET session_replication_role = replica;
CREATE TEMP TABLE hosp AS SELECT gen_random_uuid() AS id, n, CASE WHEN n = 1 THEN 300000 ELSE 7000 END AS cnt FROM generate_series(1, 31) n;
INSERT INTO "Patients" ("Id","HospitalId","Uhid","FullName","Gender","Phone","City","IsActive","RegisteredDate","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT gen_random_uuid(), h.id, 'UHID-2026-' || lpad(g::text, 6, '0'),
  (ARRAY['Aarav','Vivaan','Aditya','Sai','Arjun','Rohan','Priya','Ananya','Diya','Kavya','Meera','Neha','Rahul','Amit','Suresh','Ramesh','Lakshmi','Sunita','Pooja','Deepak'])[1+floor(random()*20)::int]
   || ' ' || (ARRAY['Sharma','Verma','Patel','Reddy','Nair','Iyer','Singh','Gupta','Das','Khan','Joshi','Mehta','Rao','Kulkarni','Chopra','Bose','Pillai','Menon','Yadav','Shah'])[1+floor(random()*20)::int],
  (ARRAY['Male','Female','Other'])[1 + (g % 3)], '9' || lpad((floor(random()*1e9))::bigint::text, 9, '0'),
  (ARRAY['Mumbai','Pune','Delhi','Chennai','Hyderabad','Bengaluru','Kolkata','Nagpur','Jaipur','Lucknow','Surat','Indore','Kochi','Patna','Bhopal'])[1+floor(random()*15)::int], true,
  current_date - (g % 1500), now() - make_interval(mins => g), now(), false
FROM hosp h, generate_series(1, h.cnt) g;
