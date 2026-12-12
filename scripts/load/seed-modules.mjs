// Creates sample data for the module screens (wards, beds, admissions, lab/radiology orders, pharmacy, memberships,
// housekeeping, nursing) for ONE scratch hospital, through the real API, so the screens can be reviewed with data.
//   node seed-modules.mjs [--hospital 1] [--api http://127.0.0.1:5101]
import { Api, loadFixture } from './lib.mjs';

const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : d; };
const BASE = arg('api', 'http://127.0.0.1:5101') + '/api/v1';
const api = new Api(BASE);
const h = loadFixture().hospitals[+arg('hospital', 1) - 1];
const login = await api.call('POST', '/auth/login', { body: { username: h.admin, password: h.password } });
if (login.status !== 200) throw new Error('login failed ' + login.status);
const token = login.json.token;
const call = async (m, p, body, label) => {
  const r = await api.call(m, p, { token, body });
  if (r.status < 200 || r.status >= 300) { console.log(`  ! ${label || m + ' ' + p}: ${r.status} ${r.text.slice(0, 220)}`); return null; }
  console.log(`  ok ${label || m + ' ' + p}`);
  return r.json;
};
const today = new Date().toISOString().slice(0, 10);
const plusDays = n => new Date(Date.now() + n * 86400000).toISOString().slice(0, 10);

const patients = (await call('GET', '/patients?page=1&pageSize=12', undefined, 'list patients'))?.items ?? [];
const doctors = h.doctors;
const employees = (await call('GET', '/employees?page=1&pageSize=10', undefined, 'list employees'));
const empList = employees?.items ?? employees ?? [];
console.log(`patients ${patients.length}, doctors ${doctors.length}, employees ${empList.length}`);

// Wards and beds
const wards = [];
for (const [name, floor] of [['General Ward', '1'], ['ICU', '2'], ['Private Rooms', '3']]) {
  const w = await call('POST', '/beds/wards', { name, floor, genderType: 'Mixed' }, 'ward ' + name);
  if (w) wards.push(w);
}
const beds = [];
for (const w of wards) for (let i = 1; i <= 4; i++) {
  const b = await call('POST', '/beds', { wardId: w.id, bedNumber: `${w.name[0]}-${100 + i}`, roomNumber: `R${i}`, dailyRate: 1500 + 500 * wards.indexOf(w), cleaningCharge: 200 }, `bed ${w.name[0]}-${100 + i}`);
  if (b) beds.push(b);
}

// Admissions (3 patients)
const admissions = [];
for (let i = 0; i < 3 && patients[i] && beds[i * 2]; i++) {
  const a = await call('POST', '/admissions', { patientId: patients[i].id, doctorId: doctors[i % doctors.length].id, bedId: beds[i * 2].id, admissionReason: ['Fever and dehydration', 'Post-operative care', 'Chest pain observation'][i], initialDeposit: 5000, initialPaymentMode: 'Cash' }, 'admission ' + (i + 1));
  if (a) admissions.push(a);
}

// Diagnostics: a lab and a radiology department with tests, then orders
const labDept = await call('POST', '/diagnostics/departments', { code: 'LAB', name: 'Laboratory', serviceType: 'Specimen', reportType: 'Structured', workflowType: 'SampleWorkflow', sortOrder: 1 }, 'lab department');
const radDept = await call('POST', '/diagnostics/departments', { code: 'RAD', name: 'Radiology', serviceType: 'Direct', reportType: 'Narrative', workflowType: 'AppointmentWorkflow', sortOrder: 2 }, 'radiology department');
const tests = [];
for (const t of [
  { name: 'Complete Blood Count', category: 'Laboratory', departmentId: labDept?.id, sampleType: 'Blood', standardTurnaroundHours: 4, opPrice: 350, ipPrice: 300, taxPercentage: 0, parameters: [{ name: 'Hemoglobin', unit: 'g/dL', normalRange: '12-16' }] },
  { name: 'Blood Glucose Fasting', category: 'Laboratory', departmentId: labDept?.id, sampleType: 'Blood', standardTurnaroundHours: 2, opPrice: 120, ipPrice: 100, taxPercentage: 0, parameters: [{ name: 'Glucose', unit: 'mg/dL', normalRange: '70-100' }] },
  { name: 'Chest X-Ray', category: 'Radiology', departmentId: radDept?.id, standardTurnaroundHours: 2, opPrice: 600, ipPrice: 550, taxPercentage: 0, parameters: [] },
  { name: 'Ultrasound Abdomen', category: 'Radiology', departmentId: radDept?.id, standardTurnaroundHours: 3, opPrice: 1200, ipPrice: 1100, taxPercentage: 0, parameters: [] },
]) { const r = await call('POST', '/diagnostics/tests', t, 'test ' + t.name); if (r) tests.push({ ...r, _cat: t.category }); }
for (let i = 0; i < 6 && patients[i] && tests.length; i++) {
  const t = tests[i % tests.length];
  await call('POST', '/diagnostics/orders', { diagnosticTestId: t.id, patientId: patients[i].id, patientName: patients[i].fullName, doctorId: doctors[0].id, doctorName: doctors[0].name, testName: t.name, department: t.departmentName ?? t._cat, departmentId: t.departmentId, testPrice: t.opPrice ?? 300, amountReceived: i % 2 === 0, priority: i === 0 ? 'Urgent' : 'Routine', clinicalNotes: 'Sample order for UI review' }, `order ${i + 1} ${t.name}`);
}

// Pharmacy: medicines with stock (one low, one near expiry), a purchase receipt
const meds = [];
for (const m of [
  ['Paracetamol 500mg', 'Paracetamol', 'Tablet', 'strip', 25, 40, 200, 'PCM-A1', plusDays(400)],
  ['Amoxicillin 250mg', 'Amoxicillin', 'Capsule', 'strip', 90, 30, 8, 'AMX-B2', plusDays(25)],
  ['Cetirizine 10mg', 'Cetirizine', 'Tablet', 'strip', 30, 20, 120, 'CTZ-C3', plusDays(300)],
  ['Normal Saline 500ml', 'Sodium chloride', 'Injection', 'bottle', 45, 50, 60, 'NS-D4', plusDays(200)],
  ['Cough Syrup 100ml', 'Dextromethorphan', 'Syrup', 'bottle', 70, 25, 5, 'CS-E5', plusDays(12)],
]) { const r = await call('POST', '/medicines', { name: m[0], genericName: m[1], form: m[2], unit: m[3], unitPrice: m[4], reorderLevel: m[5], stockQuantity: m[6], batchNumber: m[7], expiryDate: m[8] }, 'medicine ' + m[0]); if (r) meds.push(r); }
if (meds[0]) await call('POST', '/pharmacy/stock/receipts', { medicineId: meds[0].id, invoiceReference: 'INV-1001', batchNumber: 'PCM-A9', expiryDate: plusDays(700), quantity: 100, rate: 22, supplier: 'Sample Distributors' }, 'stock receipt');
// (a sale needs a batch id; sales are exercised through the UI)
if (false) await call('POST', '/pharmacy/sales', { patientId: patients[0].id, patientName: patients[0].fullName, paymentMode: 'Cash', items: [{ medicineId: meds[0].id, quantity: 2 }] }, 'pharmacy sale');

// Memberships
const plan = await call('POST', '/memberships/plans', { name: 'Family Care 12M', months: 12, discountPercent: 10, purchaseFee: 2000, renewalFee: 1500, includesPharmacy: true, isActive: true, services: ['Laboratory', 'Radiology'] }, 'membership plan');
if (plan) for (let i = 0; i < 2 && patients[i]; i++) await call('POST', '/memberships', { patientId: patients[i].id, membershipPlanId: plan.id, startDate: today, paymentMode: 'Cash' }, 'membership ' + (i + 1));

// Housekeeping
for (const [area, kind, priority] of [['Ward G-101', 'Discharge cleaning', 'Urgent'], ['ICU corridor', 'Routine cleaning', 'Normal'], ['Room P-301', 'Spill cleanup', 'Normal']])
  await call('POST', '/housekeeping/tasks', { area, kind, priority }, 'housekeeping ' + area);

// Nursing (needs an employee to attribute entries to)
const nurse = empList[0];
if (nurse && admissions[0]) {
  await call('PUT', `/nursing/assignments/${admissions[0].id}`, { nurseEmployeeId: nurse.id }, 'nurse assignment');
  await call('POST', '/nursing/entries', { admissionId: admissions[0].id, nurseEmployeeId: nurse.id, kind: 'Observation', text: 'Patient comfortable, vitals stable.' }, 'nursing entry');
  await call('POST', '/nursing/tasks', { admissionId: admissions[0].id, name: 'Check IV line', assigneeEmployeeId: nurse.id, priority: 'Urgent', dueAtUtc: new Date(Date.now() + 3600e3).toISOString() }, 'care task');
}
console.log('done');
