using System;
using System.Collections.Generic;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;

namespace HMS.Application.Common;

/// <summary>
/// The one place that decides which action buttons a list row offers. It combines the row's status with the signed-in user's permissions, so the
/// screens only draw what the API lists in <c>allowedActions</c> and never test a status or a permission themselves. Each rule here matches a rule
/// the endpoint enforces; an action that is not listed is also refused if called directly.
/// </summary>
public static class RowActions
{
    public static List<string> Appointment(Appointment a, ICurrentUserService user, bool hasInvoice, DateOnly today)
    {
        var list = new List<string> { "view" };
        var change = user.Has("appointments.update_status");
        if (a.Status is "Booked" or "Scheduled")
        {
            if (change && a.AppointmentDate == today) list.Add("check_in");
            if (change) { list.Add("reschedule"); list.Add("cancel"); }
        }
        // Opening the OPD paper of a checked-in patient completes the visit, so it needs the status permission; a completed visit only needs read.
        if (a.Status == "Completed" || (a.Status is "Checked in" or "In Consultation" && change)) list.Add("opd");
        if (a.Status == "Completed" && !hasInvoice && user.Has("billing.create")) list.Add("bill");
        if (hasInvoice && user.Has("billing.read")) list.Add("invoice");
        return list;
    }

    public static List<string> OpInvoice(decimal balanceDue, ICurrentUserService user)
    {
        var list = new List<string> { "view", "invoice" };
        if (user.Has("billing.create")) list.Add("add_services");
        if (user.Has("billing.collect") && balanceDue > 0) list.Add("collect");
        return list;
    }

    public static List<string> Admission(string status, decimal balanceDue, ICurrentUserService user)
    {
        var list = new List<string> { "view", "invoice" };
        var admitted = status != "Discharged";
        if (admitted && user.Has("admissions.charges.add")) list.Add("add_services");
        if (user.Has("billing.collect") && balanceDue > 0) list.Add("collect");
        if (admitted && user.Has("admissions.discharge")) list.Add("discharge");
        return list;
    }

    public static List<string> PharmacySale() => new() { "view" };

    public static List<string> Diagnostic(DiagnosticOrder o, ICurrentUserService user)
    {
        var radiology = o.Department == "Radiology";
        var role = user.Has(radiology ? "radiology.report" : "lab.collect");
        var enter = user.Has(radiology ? "radiology.report" : "lab.results");
        var list = new List<string>();
        switch (o.Status)
        {
            case "Ordered":
                if (role) { list.Add("collect_sample"); list.Add("cancel"); }
                break;
            case "Collected":
                if (enter) list.Add("enter_values");
                if (role) { list.Add("send_external"); list.Add("cancel"); }
                break;
            case "ExternalSent":
                if (role && o.ExternalReceivedAtUtc == null) list.Add("result_received");
                if (o.ExternalReceivedAtUtc != null && enter) list.Add("enter_values");
                if (role) { list.Add("bring_back"); list.Add("cancel"); }
                break;
            case "Completed":
                list.Add("generate_report"); list.Add("view");
                break;
        }
        return list;
    }
}
