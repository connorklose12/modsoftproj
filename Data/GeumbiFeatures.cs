using Microsoft.EntityFrameworkCore;

namespace WCMS.Data;

// ================= TABLES =================

// Links a provider's login email to a Provider record, so the schedule page knows who is signed in.
public class ProviderLogin
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public int ProviderId { get; set; }
}

public class WaitlistEntry
{
    public int Id { get; set; }
    public string ClientUserId { get; set; } = "";
    public int ServiceId { get; set; }
    public Service? Service { get; set; }
    public int ProviderId { get; set; }
    public Provider? Provider { get; set; }
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "Waiting";   // Waiting, Booked, Left
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class RefundRequest
{
    public int Id { get; set; }
    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }
    [Precision(10, 2)] public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "Pending";   // Pending, Approved, Rejected
    public string RequestedBy { get; set; } = "";
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
}

public record WaitlistRow(WaitlistEntry Entry, int Position, List<DateTime> OpenTimes);
public record RefundChoice(Appointment Appointment, string ClientEmail, decimal Remaining);
public record RefundRow(RefundRequest Request, string ClientEmail);

// ================= RULES FOR THE SCHEDULE, WAITLIST, AND REFUND PAGES =================
public class GeumbiService(ApplicationDbContext db, BookingService booking)
{
    // Demo data: the login provider@wcms.test is the first provider in the list.
    public async Task SeedAsync()
    {
        if (await db.ProviderLogins.AnyAsync()) return;
        var first = await db.Providers.OrderBy(p => p.Id).FirstOrDefaultAsync();
        if (first is null) return;
        db.ProviderLogins.Add(new ProviderLogin { Email = "provider@wcms.test", ProviderId = first.Id });
        await db.SaveChangesAsync();
    }

    // ---------- provider schedule ----------
    public async Task<Provider?> ProviderForAsync(string email)
    {
        var link = await db.ProviderLogins.FirstOrDefaultAsync(l => l.Email == email);
        return link is null ? null : await db.Providers.FindAsync(link.ProviderId);
    }

    public Task<List<Availability>> WindowsAsync(int providerId) =>
        db.Availabilities.Where(a => a.ProviderId == providerId)
          .OrderBy(a => a.Day).ThenBy(a => a.StartTime).ToListAsync();

    public async Task<string?> AddWindowAsync(int providerId, DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        if (end <= start) return "The end time must be after the start time.";
        var overlaps = await db.Availabilities.AnyAsync(a => a.ProviderId == providerId
            && a.Day == day && a.StartTime < end && a.EndTime > start);
        if (overlaps) return "That overlaps a window you already have.";
        db.Availabilities.Add(new Availability { ProviderId = providerId, Day = day, StartTime = start, EndTime = end });
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> RemoveWindowAsync(int providerId, int windowId)
    {
        var w = await db.Availabilities.FirstOrDefaultAsync(a => a.Id == windowId && a.ProviderId == providerId);
        if (w is null) return "Window not found.";

        // A window with a future booking cannot be removed.
        var future = await db.Appointments.Where(a => a.ProviderId == providerId
            && a.Status == AppointmentStatus.Confirmed && a.StartTime >= DateTime.Now).ToListAsync();
        if (future.Any(a => a.StartTime.DayOfWeek == w.Day
            && TimeOnly.FromDateTime(a.StartTime) < w.EndTime && TimeOnly.FromDateTime(a.EndTime) > w.StartTime))
            return "A client has a booking in that window, so it cannot be removed.";

        db.Availabilities.Remove(w);
        await db.SaveChangesAsync();
        return null;
    }

    // ---------- waitlist ----------
    public async Task<string?> JoinWaitlistAsync(string userId, int serviceId, int providerId, DateOnly date)
    {
        if (date < DateOnly.FromDateTime(DateTime.Today)) return "Pick a date that has not passed.";
        if ((await booking.OpenSlotsAsync(serviceId, providerId, date)).Count > 0)
            return "There are open times that day. Please book one on the Booking page.";
        var already = await db.WaitlistEntries.AnyAsync(w => w.ClientUserId == userId && w.ServiceId == serviceId
            && w.ProviderId == providerId && w.Date == date && w.Status == "Waiting");
        if (already) return "You are already on that waitlist.";

        db.WaitlistEntries.Add(new WaitlistEntry { ClientUserId = userId, ServiceId = serviceId, ProviderId = providerId, Date = date });
        await db.SaveChangesAsync();
        return null;
    }

    // Only the person first in line is shown the open times (first in, first out).
    public async Task<List<WaitlistRow>> MyWaitlistAsync(string userId)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var mine = await db.WaitlistEntries.Include(w => w.Service).Include(w => w.Provider)
            .Where(w => w.ClientUserId == userId && w.Status == "Waiting" && w.Date >= today)
            .OrderBy(w => w.Date).ToListAsync();

        var rows = new List<WaitlistRow>();
        foreach (var w in mine)
        {
            var ahead = await db.WaitlistEntries.CountAsync(o => o.Status == "Waiting" && o.ServiceId == w.ServiceId
                && o.ProviderId == w.ProviderId && o.Date == w.Date && o.CreatedAt < w.CreatedAt);
            var open = ahead == 0 ? await booking.OpenSlotsAsync(w.ServiceId, w.ProviderId, w.Date) : new List<DateTime>();
            rows.Add(new WaitlistRow(w, ahead + 1, open));
        }
        return rows;
    }

    public async Task<(bool Ok, string Message)> BookFromWaitlistAsync(string userId, int entryId, DateTime start)
    {
        var w = await db.WaitlistEntries.FirstOrDefaultAsync(x => x.Id == entryId && x.ClientUserId == userId && x.Status == "Waiting");
        if (w is null) return (false, "Waitlist entry not found.");
        var result = await booking.BookAsync(userId, w.ServiceId, w.ProviderId, start);
        if (result.Ok) { w.Status = "Booked"; await db.SaveChangesAsync(); }
        return result;
    }

    public async Task LeaveWaitlistAsync(string userId, int entryId)
    {
        var w = await db.WaitlistEntries.FirstOrDefaultAsync(x => x.Id == entryId && x.ClientUserId == userId);
        if (w is null) return;
        w.Status = "Left";
        await db.SaveChangesAsync();
    }

    // ---------- refunds (a refund returns a late fee, never more than the fee) ----------
    async Task<Dictionary<string, string>> EmailsAsync(IEnumerable<string> ids)
    {
        var list = ids.Distinct().ToList();
        return await db.Users.Where(u => list.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email ?? u.UserName ?? "");
    }

    public async Task<List<RefundChoice>> RefundChoicesAsync()
    {
        var appts = await db.Appointments.Include(a => a.Service).Where(a => a.Fee > 0)
            .OrderByDescending(a => a.StartTime).ToListAsync();
        var asked = await db.RefundRequests.Where(r => r.Status != "Rejected").GroupBy(r => r.AppointmentId)
            .Select(g => new { Id = g.Key, Total = g.Sum(r => r.Amount) }).ToListAsync();
        var emails = await EmailsAsync(appts.Select(a => a.ClientUserId));

        return appts.Select(a => new RefundChoice(a, emails.GetValueOrDefault(a.ClientUserId, "unknown"),
                a.Fee - (asked.FirstOrDefault(x => x.Id == a.Id)?.Total ?? 0)))
            .Where(c => c.Remaining > 0).ToList();
    }

    public async Task<string?> RequestRefundAsync(int appointmentId, decimal amount, string reason, string requestedBy)
    {
        var choice = (await RefundChoicesAsync()).FirstOrDefault(c => c.Appointment.Id == appointmentId);
        if (choice is null) return "That appointment has nothing left to refund.";
        if (amount <= 0) return "Enter an amount above zero.";
        if (amount > choice.Remaining) return $"The most you can refund is {choice.Remaining:C}.";
        if (string.IsNullOrWhiteSpace(reason)) return "Please give a reason.";

        db.RefundRequests.Add(new RefundRequest { AppointmentId = appointmentId, Amount = amount, Reason = reason.Trim(), RequestedBy = requestedBy });
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<List<RefundRow>> RefundRequestsAsync()
    {
        var list = await db.RefundRequests.Include(r => r.Appointment).ThenInclude(a => a!.Service)
            .OrderByDescending(r => r.Id).Take(30).ToListAsync();
        var emails = await EmailsAsync(list.Select(r => r.Appointment!.ClientUserId));
        return list.Select(r => new RefundRow(r, emails.GetValueOrDefault(r.Appointment!.ClientUserId, "unknown"))).ToList();
    }

    // The page only shows the Approve and Reject buttons to the Manager role.
    public async Task<string?> DecideAsync(int requestId, bool approve, string manager)
    {
        var r = await db.RefundRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.Status == "Pending");
        if (r is null) return "Request not found or already decided.";
        r.Status = approve ? "Approved" : "Rejected";
        r.DecidedBy = manager;
        r.DecidedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return null;
    }
}
