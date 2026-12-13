# WCMS simple starter: 2 code files + 3 small edits

Does the same thing as the first version: book an open slot (no double-booking), then cancel with the
24-hour fee rule and the 3-strikes suspension. It is just fewer files. Not compiled in the sandbox, so build it
in Visual Studio and fix any small typo the compiler shows.

## Setup (about 15 minutes, on a computer)
1. Visual Studio > Create a new project > **Blazor Web App**.
   Name: **WCMS**. Authentication: **Individual Accounts**. Interactive render mode: **Server**. Interactivity location: **Global**.
2. Copy in the two files:
   - `WcmsCore.cs` goes in the `Data` folder
   - `Booking.razor` goes in `Components/Pages`
3. **Edit 1: `Data/ApplicationDbContext.cs`.** Inside the class, under the constructor, add:

       public DbSet<Service> Services => Set<Service>();
       public DbSet<Provider> Providers => Set<Provider>();
       public DbSet<Availability> Availabilities => Set<Availability>();
       public DbSet<Appointment> Appointments => Set<Appointment>();
       public DbSet<ClientProfile> ClientProfiles => Set<ClientProfile>();

4. **Edit 2: `Program.cs`.** Add this line before `var app = builder.Build();`

       builder.Services.AddScoped<BookingService>();

   and add this block right after `var app = builder.Build();`

       using (var scope = app.Services.CreateScope())
       {
           var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
           await db.Database.MigrateAsync();
           await SeedData.EnsureAsync(db);
       }

5. **Edit 3: `Components/Layout/NavMenu.razor`.** Copy one existing `nav-item` block and point it at `booking`
   with the text "Booking".
6. **Edit 4: `Documents\WCMS\WCMS.csproj` .** make sure this ItemGroup section is written as the most current version for each of the following, so currently as of December 2026, it should be replaced to this: 

       <ItemGroup>
       <PackageReference Include="Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore" Version="10.0.16" />
       <PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.16" />
       <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.16" />
       <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.16" PrivateAssets="all" />
       <PackageReference Include="Microsoft.EntityFrameworkCore.Tools" Version="10.0.16" />
       </ItemGroup> 

7. Tools > NuGet Package Manager > Package Manager Console, run:

       Add-Migration AddWellnessTables
       Update-Database

8. Press F5. Register (the template shows a "confirm your account" link in development), log in, open Booking.

## Quick demo checks
- Book a slot, then look again: that slot is gone (no double-booking).
- Cancel a booking more than 24 hours away: free. Book one starting in 3 to 20 hours and cancel it: 50% fee and a strike.
- Three late cancellations in 30 days: bookings are suspended for 7 days.

## Honest limits (say so in the demo)
- No payment step yet: booking is confirmed immediately.
- Everyone gets the Guest rules (14 days ahead). Members get 30 days once memberships are built.
- Policy numbers are constants at the top of BookingService. They become Admin settings later.
- Times use the computer's local time (the SRS says UTC; this is a deliberate simplification).

