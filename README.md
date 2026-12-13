# WCMS simple starter

Starts with the database tables and sample data. Not compiled in the sandbox, so build it
in Visual Studio and fix any small typo the compiler shows.

## Setup (about 15 minutes, on a computer)
1. Visual Studio > Create a new project > **Blazor Web App**.
   Name: **WCMS**. Authentication: **Individual Accounts**. Interactive render mode: **Server**. Interactivity location: **Global**.
2. Copy in the file:
   - `WcmsCore.cs` goes in the `Data` folder
3. **Edit 1: `Data/ApplicationDbContext.cs`.** Inside the class, under the constructor, add:

       public DbSet<Service> Services => Set<Service>();
       public DbSet<Provider> Providers => Set<Provider>();
       public DbSet<Availability> Availabilities => Set<Availability>();
       public DbSet<Appointment> Appointments => Set<Appointment>();
       public DbSet<ClientProfile> ClientProfiles => Set<ClientProfile>();

4. **Edit 2: `Program.cs`.** Add this block right after `var app = builder.Build();`

       using (var scope = app.Services.CreateScope())
       {
           var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
           await db.Database.MigrateAsync();
           await SeedData.EnsureAsync(db);
       }

5. Tools > NuGet Package Manager > Package Manager Console, run:

       Add-Migration AddWellnessTables
       Update-Database

6. Press F5.
