##
**This branch is just the ConnorBranch with all the ReadMe steps completed to turn it into a full Visual Studio project, so this is the better branch to push to. If you wanna see the 2 files that were created just for the project to get a clear understanding on what I added, you can go to the ConnorBranch.

# WCMS simple starter: 2 code files + 3 small edits

WCMS is a Blazor web app for a wellness center that lets signed-in clients book open appointment times with providers and prevents double-booking. Clients can also cancel appointments, with a 50% fee and a strike for cancellations under 24 hours' notice, and three strikes in 30 days suspends booking for 7 days.

## Setup (about 15 minutes, on a computer)
**IF PROGRAM ISN"T WORKING `Documents\WCMS\WCMS.csproj` .** make sure this ItemGroup section is written as the most current version for each of the following, so currently as of December 2026, it says this: 

       <ItemGroup>
       <PackageReference Include="Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore" Version="10.0.16" />
       <PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.16" />
       <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.16" />
       <PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.16" PrivateAssets="all" />
       <PackageReference Include="Microsoft.EntityFrameworkCore.Tools" Version="10.0.16" />
       </ItemGroup> 

Open project in Visual Studio Code. Tools > NuGet Package Manager > Package Manager Console, run:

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

    