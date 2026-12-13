using System.Data;
using Microsoft.EntityFrameworkCore;

namespace WCMS.Data;

// ================= TABLES (SRS Section 3.4 / 3.8) =================
public enum AppointmentStatus { Confirmed, Cancelled, Completed, NoShow }

public class Service
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationMin { get; set; }
    public string ProviderType { get; set; } = "";
    public bool IsActive { get; set; } = true;
    [Precision(10, 2)] public decimal IntroPrice { get; set; }
    [Precision(10, 2)] public decimal NonMemberPrice { get; set; }
    [Precision(10, 2)] public decimal MemberPrice { get; set; }
}

public class Provider
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ProviderType { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

// One working window for one provider on one weekday (Geumbi's schedule page edits these).
public class Availability
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public DayOfWeek Day { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}

public class Appointment
{
    public int Id { get; set; }
    public string ClientUserId { get; set; } = "";
    public int ProviderId { get; set; }
    public Provider? Provider { get; set; }
    public int ServiceId { get; set; }
    public Service? Service { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Confirmed;
    [Precision(10, 2)] public decimal Price { get; set; }
    [Precision(10, 2)] public decimal Fee { get; set; }
    public bool IsStrike { get; set; }
    public DateTime? CancelledAt { get; set; }
}

public class ClientProfile
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public DateTime? SuspendedUntil { get; set; }
}

// ================= SAMPLE DATA (SRS Appendix A.5) =================
public static class SeedData
{
    public static async Task EnsureAsync(ApplicationDbContext db)
    {
        if (await db.Services.AnyAsync()) return;

        db.Services.AddRange(
            new Service { Name = "Relaxation Massage (60 min)", Description = "Full-body relaxation massage.", DurationMin = 60, ProviderType = "Massage Therapist", IntroPrice = 80, NonMemberPrice = 130, MemberPrice = 70 },
            new Service { Name = "Assisted Stretch (30 min)", Description = "One-on-one assisted stretching.", DurationMin = 30, ProviderType = "Stretch Provider", IntroPrice = 46, NonMemberPrice = 65, MemberPrice = 41 },
            new Service { Name = "Facial (60 min)", Description = "Customized facial treatment.", DurationMin = 60, ProviderType = "Esthetician", IntroPrice = 80, NonMemberPrice = 130, MemberPrice = 70 });

        var providers = new[]
        {
            new Provider { Name = "Alex Rivera", ProviderType = "Massage Therapist" },
            new Provider { Name = "Jordan Lee", ProviderType = "Stretch Provider" },
            new Provider { Name = "Sam Patel", ProviderType = "Esthetician" }
        };
        db.Providers.AddRange(providers);
        await db.SaveChangesAsync();

        foreach (var p in providers)
            for (var d = DayOfWeek.Monday; d <= DayOfWeek.Friday; d++)
                db.Availabilities.Add(new Availability { ProviderId = p.Id, Day = d, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0) });
        await db.SaveChangesAsync();
    }
}

// ================= BUSINESS RULES (SRS BR-05 to BR-15) =================
// Times use the computer's local time (one center, one time zone) to keep the code simple.
public class BookingService(ApplicationDbContext db)
{
    // SRS NFR-13: these become Admin-editable settings later.
    const int FreeCancelHours = 24, MinLeadHours = 2, DaysAhead = 14;
    const int StrikeLimit = 3, StrikeDays = 30, SuspendDays = 7;
    const decimal LateFeeRate = 0.5m;

    public Task<List<Service>> GetServicesAsync() =>
        db.Services.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();

    public async Task<List<Provider>> GetProvidersAsync(int serviceId)
    {
        var type = (await db.Services.FindAsync(serviceId))?.ProviderType;
        return await db.Providers.Where(p => p.IsActive && p.ProviderType == type).OrderBy(p => p.Name).ToListAsync();
    }

    public Task<List<Appointment>> GetMyAppointmentsAsync(string userId) =>
        db.Appointments.Include(a => a.Service).Include(a => a.Provider)
          .Where(a => a.ClientUserId == userId).OrderByDescending(a => a.StartTime).ToListAsync();

    // Only open slots: inside the provider's hours, not already booked, at least 2 hours from now.
    public async Task<List<DateTime>> OpenSlotsAsync(int serviceId, int providerId, DateOnly date)
    {
        var slots = new List<DateTime>();
        var svc = await db.Services.FindAsync(serviceId);
        var prov = await db.Providers.FindAsync(providerId);
        if (svc is null || prov is null || prov.ProviderType != svc.ProviderType) return slots;

        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var booked = await db.Appointments.Where(a => a.ProviderId == providerId
            && a.Status == AppointmentStatus.Confirmed
            && a.StartTime < dayStart.AddDays(1) && a.EndTime > dayStart).ToListAsync();
        var windows = await db.Availabilities.Where(w => w.ProviderId == providerId && w.Day == date.DayOfWeek).ToListAsync();

        foreach (var w in windows)
        {
            var close = date.ToDateTime(w.EndTime);
            for (var t = date.ToDateTime(w.StartTime); t.AddMinutes(svc.DurationMin) <= close; t = t.AddMinutes(15))
            {
                var end = t.AddMinutes(svc.DurationMin);
                if (t >= DateTime.Now.AddHours(MinLeadHours) && !booked.Any(b => b.StartTime < end && b.EndTime > t))
                    slots.Add(t);
            }
        }
        return slots;
    }

    public async Task<(bool Ok, string Message)> BookAsync(string userId, int serviceId, int providerId, DateTime start)
    {
        var svc = await db.Services.FindAsync(serviceId);
        if (svc is null) return (false, "Service not found.");

        var profile = await db.ClientProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile?.SuspendedUntil > DateTime.Now)
            return (false, $"Booking is suspended until {profile.SuspendedUntil:MMM d}.");
        if (start > DateTime.Now.AddDays(DaysAhead))
            return (false, "You can book up to 14 days ahead.");

        var end = start.AddMinutes(svc.DurationMin);

        // Serializable transaction: two people clicking the same slot at once cannot both get it.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!(await OpenSlotsAsync(serviceId, providerId, DateOnly.FromDateTime(start))).Contains(start))
            return (false, "Sorry, that time is no longer available.");
        if (await db.Appointments.AnyAsync(a => a.ClientUserId == userId
            && a.Status == AppointmentStatus.Confirmed && a.StartTime < end && a.EndTime > start))
            return (false, "You already have a booking at that time.");

        var firstTime = !await db.Appointments.AnyAsync(a => a.ClientUserId == userId);   // intro price once
        db.Appointments.Add(new Appointment
        {
            ClientUserId = userId, ProviderId = providerId, ServiceId = serviceId,
            StartTime = start, EndTime = end,
            Price = firstTime ? svc.IntroPrice : svc.NonMemberPrice
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (true, $"Booked {svc.Name} on {start:ddd MMM d 'at' h:mm tt}.");
    }

    // 0 = free cancellation; otherwise 50% of the price.
    public static decimal LateFee(Appointment a) =>
        (a.StartTime - DateTime.Now).TotalHours >= FreeCancelHours ? 0 : Math.Round(a.Price * LateFeeRate, 2);

    public async Task<string> CancelAsync(string userId, int appointmentId)
    {
        // Filtering by ClientUserId means a client can only cancel their own bookings.
        var a = await db.Appointments.FirstOrDefaultAsync(x => x.Id == appointmentId
            && x.ClientUserId == userId && x.Status == AppointmentStatus.Confirmed);
        if (a is null) return "Appointment not found.";

        var fee = LateFee(a);
        a.Status = AppointmentStatus.Cancelled;
        a.CancelledAt = DateTime.Now;
        a.Fee = fee;
        a.IsStrike = fee > 0;
        await db.SaveChangesAsync();
        if (fee > 0) await SuspendIfThreeStrikesAsync(userId);
        return fee > 0 ? $"Cancelled. Late fee of {fee:C} recorded (1 strike)." : "Cancelled. No charge.";
    }

    // 3 strikes in 30 days => 7-day booking suspension.
    async Task SuspendIfThreeStrikesAsync(string userId)
    {
        var since = DateTime.Now.AddDays(-StrikeDays);
        var strikes = await db.Appointments.CountAsync(a => a.ClientUserId == userId && a.IsStrike && a.CancelledAt >= since);
        if (strikes < StrikeLimit) return;

        var p = await db.ClientProfiles.FirstOrDefaultAsync(x => x.UserId == userId);
        if (p is null) db.ClientProfiles.Add(p = new ClientProfile { UserId = userId });
        p.SuspendedUntil = DateTime.Now.AddDays(SuspendDays);
        await db.SaveChangesAsync();
    }
}
