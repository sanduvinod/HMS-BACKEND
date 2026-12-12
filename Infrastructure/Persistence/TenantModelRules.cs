using System;
using System.Collections.Generic;
using System.Linq;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace HMS.Infrastructure.Persistence;

public static class TenantModelRules
{
    public static readonly IReadOnlyDictionary<string, Type> References = new Dictionary<string, Type>
    {
        ["PatientId"] = typeof(Patient),
        ["CurrentPatientId"] = typeof(Patient),
        ["DoctorId"] = typeof(Doctor),
        ["AssignedDoctorId"] = typeof(Doctor),
        ["AdmissionId"] = typeof(Admission),
        ["CurrentAdmissionId"] = typeof(Admission),
        ["ConsultationId"] = typeof(ClinicalConsultation),
        ["AppointmentId"] = typeof(Appointment),
        ["RoomId"] = typeof(Room),
        ["BedId"] = typeof(Bed),
        ["WardId"] = typeof(Ward),
        ["EmployeeId"] = typeof(Employee),
        ["MedicineId"] = typeof(Medicine),
        ["MajorCategoryId"] = typeof(MedicineCategory),
        ["MinorCategoryId"] = typeof(MedicineCategory),
        ["ParentCategoryId"] = typeof(MedicineCategory),
        ["ManufacturerId"] = typeof(PharmacyManufacturer),
        ["SupplierId"] = typeof(PharmacySupplier),
        ["PrescriptionId"] = typeof(Prescription),
        ["InvoiceId"] = typeof(OpInvoice),
        ["RoleId"] = typeof(Role),
        ["BatchId"] = typeof(MedicineBatch),
        ["NurseEmployeeId"] = typeof(Employee),
        ["AssigneeEmployeeId"] = typeof(Employee),
        ["SaleId"] = typeof(PharmacySale),
        ["SaleLineId"] = typeof(PharmacySaleLine),
        ["MembershipPlanId"] = typeof(MembershipPlan),
        ["RenewedFromMembershipId"] = typeof(PatientMembership),
        ["VendorId"] = typeof(Vendor),
        ["VendorPayableId"] = typeof(VendorPayable),
        ["DoctorEarningId"] = typeof(DoctorEarning),
        ["RegisterRecordId"] = typeof(RegisterRecord),
    };

    private static readonly HashSet<(Type Dependent, Type Principal)> CascadeAllowed = new()
    {
        (typeof(RolePermission), typeof(Role)),
    };

    public static void Apply(ModelBuilder modelBuilder)
    {
        var model = modelBuilder.Model;

        foreach (var entity in model.GetEntityTypes())
        {
            var key = entity.FindPrimaryKey();
            if (key is { Properties.Count: 1 } && key.Properties[0].ClrType == typeof(Guid))
                key.Properties[0].ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
        }

        foreach (var dependent in model.GetEntityTypes().ToList())
        {
            var dependentHospital = TenantColumn(dependent);
            if (dependentHospital == null) continue;

            foreach (var property in dependent.GetProperties().ToList())
            {
                if (!References.TryGetValue(property.Name, out var principalClr)) continue;
                if (property.ClrType != typeof(Guid) && property.ClrType != typeof(Guid?)) continue;
                if (property.IsPrimaryKey() && dependent.FindPrimaryKey()!.Properties.Count == 1) continue;

                var principal = model.FindEntityType(principalClr);
                var principalHospital = principal == null ? null : TenantColumn(principal);
                if (principal == null || principalHospital == null || principal == dependent && property.Name == "Id") continue;

                var principalKey = principal.FindKey(new[] { principalHospital, principal.FindProperty("Id")! })
                                   ?? principal.AddKey(new[] { principalHospital, principal.FindProperty("Id")! });
                var columns = new[] { dependentHospital, property };
                var fk = dependent.FindForeignKey(columns, principalKey, principal)
                         ?? dependent.AddForeignKey(columns, principalKey, principal);
                fk.IsRequired = !property.IsNullable;
            }
        }

        foreach (var fk in model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            if (fk.DeleteBehavior != DeleteBehavior.Cascade) continue;
            if (CascadeAllowed.Contains((fk.DeclaringEntityType.ClrType, fk.PrincipalEntityType.ClrType))) continue;
            fk.DeleteBehavior = fk.IsRequired ? DeleteBehavior.Restrict : DeleteBehavior.ClientSetNull;
        }
    }

    private static IMutableProperty? TenantColumn(IMutableEntityType entity)
    {
        if (entity.ClrType == typeof(Hospital)) return null;
        var property = entity.FindProperty("HospitalId");
        return property != null && property.ClrType == typeof(Guid) ? property : null;
    }
}
