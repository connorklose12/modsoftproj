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
