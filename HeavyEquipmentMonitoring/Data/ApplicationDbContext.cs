using HeavyEquipmentMonitoring.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HeavyEquipmentMonitoring.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Equipment> Equipment {get; set;}
    public DbSet<EquipmentSession> EquipmentSession {get; set;}
    public DbSet<EquipmentTelemetry> EquipmentTelemetry {get; set;}
    public DbSet<Inspection> Inspection {get; set;}
    public DbSet<DailyInspection> DailyInspection {get; set;}
    public DbSet<Maintenance> Maintenance {get; set;}
    public DbSet<Operator> Operator {get; set;}
    public DbSet<Project> Project {get; set;}
    public DbSet<ProjectEquipment> ProjectEquipment {get; set;}
    public DbSet<ProjectUser> ProjectUser {get; set;}
    public DbSet<Alert> Alert {get; set;}
    public DbSet<AlertRecipient> AlertRecipient {get; set;}
    public DbSet<SimulationSettings> SimulationSettings {get; set;}
    public DbSet<RentalEquipment> RentalEquipment {get; set;}
    public DbSet<SmallRental> SmallRental {get; set;}
    public DbSet<SmallRentalAssignment> SmallRentalAssignment {get; set;}
    public DbSet<UserInvitation> UserInvitation {get; set;}

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Primary Keys
        modelBuilder.Entity<Equipment>().HasKey(e => e.EquipmentID);

        modelBuilder.Entity<EquipmentSession>().HasKey(s => s.SessionID);

        modelBuilder.Entity<Inspection>().HasKey(i => i.InspectionID);

        modelBuilder.Entity<DailyInspection>().HasKey(d => d.DailyID);

        modelBuilder.Entity<Maintenance>().HasKey(m => m.MaintenanceID);

        modelBuilder.Entity<Operator>().HasKey(o => o.OperatorID);

        modelBuilder.Entity<Project>().HasKey(p => p.ProjectID);

        modelBuilder.Entity<ProjectEquipment>().HasKey(pe => pe.ProjEquipID);

        modelBuilder.Entity<ProjectUser>().HasKey(pu => pu.ProjectUserID);

        modelBuilder.Entity<Alert>().HasKey(a => a.AlertID);

        modelBuilder.Entity<AlertRecipient>().HasKey(ar => ar.RecipientID);

        modelBuilder.Entity<EquipmentTelemetry>().HasKey(et => et.TelemetryID);

        modelBuilder.Entity<SimulationSettings>().HasKey(s => s.SimulationSettingsID);

        // Table Relationships

        // Equipment -> EquipmentSession
        modelBuilder.Entity<EquipmentSession>().HasOne<Equipment>().WithMany().HasForeignKey(s => s.EquipmentID);

        // Equipment -> Inspection
        modelBuilder.Entity<Inspection>().HasOne<Equipment>().WithMany().HasForeignKey(i => i.EquipmentID).OnDelete(DeleteBehavior.Restrict);

        // Equipment -> DailyInspection
        modelBuilder.Entity<DailyInspection>().HasOne<Equipment>().WithMany().HasForeignKey(d => d.EquipmentID).OnDelete(DeleteBehavior.Restrict);

        // Equipment -> Maintenance
        modelBuilder.Entity<Maintenance>().HasOne<Equipment>().WithMany().HasForeignKey(m => m.EquipmentID);

        // Equipment -> Alert
        modelBuilder.Entity<Alert>().HasOne<Equipment>().WithMany().HasForeignKey(a => a.EquipmentID);

        // Equipment -> ProjectEquipment
        modelBuilder.Entity<ProjectEquipment>().HasOne<Equipment>().WithMany().HasForeignKey(pe => pe.EquipmentID);

         // Operator -> EquipmentSession
        modelBuilder.Entity<EquipmentSession>().HasOne<Operator>().WithMany().HasForeignKey(s => s.OperatorID);

        // ApplicationUser -> Operator
        modelBuilder.Entity<Operator>().HasOne<ApplicationUser>().WithOne().HasForeignKey<Operator>(o => o.UserID);

        // ApplicationUser -> Inspection
        modelBuilder.Entity<Inspection>().HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.UserID).OnDelete(DeleteBehavior.Restrict);

        // DailyInspection -> ApplicationUser
        modelBuilder.Entity<DailyInspection>().HasOne<ApplicationUser>().WithMany().HasForeignKey(d => d.UserID).OnDelete(DeleteBehavior.Restrict);

        // ApplicationUser -> ProjectUser
        modelBuilder.Entity<ProjectUser>().HasOne<ApplicationUser>().WithMany().HasForeignKey(pu => pu.UserID);

        // ApplicationUser -> AlertRecipient
        modelBuilder.Entity<AlertRecipient>().HasOne<ApplicationUser>().WithMany().HasForeignKey(ar => ar.UserID);

        // Project -> ProjectEquipment
        modelBuilder.Entity<ProjectEquipment>().HasOne<Project>().WithMany().HasForeignKey(pe => pe.ProjectID);

        // Project -> ProjectUser
        modelBuilder.Entity<ProjectUser>().HasOne<Project>().WithMany().HasForeignKey(pu => pu.ProjectID);

        // Inspection -> DailyInspection
        modelBuilder.Entity<DailyInspection>().HasOne<Inspection>().WithMany().HasForeignKey(d => d.InspectionID).OnDelete(DeleteBehavior.Restrict);

        // Inspection -> ProjectEquipment
        modelBuilder.Entity<Inspection>().HasOne<ProjectEquipment>().WithMany().HasForeignKey(i => i.ProjEquipID).OnDelete(DeleteBehavior.Restrict);

        // Alert -> AlertRecipient
        modelBuilder.Entity<AlertRecipient>().HasOne<Alert>().WithMany().HasForeignKey(ar => ar.AlertID);

        modelBuilder.Entity<EquipmentTelemetry>().HasOne<Equipment>().WithMany().HasForeignKey(et => et.EquipmentID).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<EquipmentTelemetry>().HasOne<ProjectEquipment>().WithMany().HasForeignKey(et => et.ProjEquipID).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<EquipmentTelemetry>().HasOne<EquipmentSession>().WithMany().HasForeignKey(et => et.SessionID).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<EquipmentTelemetry>().HasIndex(et => new{et.EquipmentID, et.StartTime});

        modelBuilder.Entity<EquipmentTelemetry>().HasIndex(et => new{et.ProjEquipID, et.StartTime});

        modelBuilder.Entity<EquipmentTelemetry>().HasIndex(et => new{et.SessionID, et.StartTime});

        modelBuilder.Entity<SimulationSettings>().ToTable("SimulationSettings", table =>
        {
            table.HasCheckConstraint("CK_SimulationSettings_SingleRecord", "SimulationSettingsID = 1");

            table.HasCheckConstraint("CK_SimulationSettings_Speed", "SimulationSpeed IN (1, 10, 60)");

            table.HasCheckConstraint("CK_SimulationSettings_Mode", "OperatingMode IN ('Manual', 'Automatic', 'Hybrid')");
        });

        modelBuilder.Entity<SimulationSettings>().HasData(new SimulationSettings
        {
            SimulationSettingsID = 1,
            OperatingMode = "Manual",
            SimulationSpeed = 1,
            WorkStartTime = new TimeSpan(7, 0, 0),
            WorkEndTime = new TimeSpan(17, 0, 0),
            WorkMonday = true,
            WorkTuesday = true,
            WorkWednesday = true,
            WorkThursday = true,
            WorkFriday = true,
            WorkSaturday = true,
            WorkSunday = false,
            MinimumRunningMinutes = 15,
            MaximumRunningMinutes = 90,
            MinimumIdleMinutes = 2,
            MaximumIdleMinutes = 15,
            MinimumOffMinutes = 5,
            MaximumOffMinutes = 30,
            SimulationTimeUtc = null,
            UpdatedAtUtc = null
        });

        modelBuilder.Entity<Maintenance>().HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.CompletedByUserID).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Maintenance>().HasIndex(m => new{m.EquipmentID, m.Status});

        modelBuilder.Entity<Maintenance>().HasIndex(m => m.DueEngineHours);

        modelBuilder.Entity<Maintenance>().HasIndex(m => m.ServiceDate);

        // Daily equipment inspection lookup
        modelBuilder.Entity<Inspection>().HasIndex(i => new{i.EquipmentID, i.InspectionDate, i.Status});

        // Inspection history by employee
        modelBuilder.Entity<Inspection>().HasIndex(i => new {i.UserID, i.InspectionDate});

        // Project inspection analytics
        modelBuilder.Entity<Inspection>().HasIndex(i => new {i.ProjEquipID, i.InspectionDate});

        // Inspection completion history
        modelBuilder.Entity<Inspection>().HasIndex(i => i.CompletedAt);

        // Retrieve checklist responses
        modelBuilder.Entity<DailyInspection>().HasIndex(d => d.InspectionID);

        // Safety defect lookup
        modelBuilder.Entity<DailyInspection>().HasIndex(d => new{d.Severity, d.InspectionID});

        // INSPECTION SUPERVISOR REVIEW
        modelBuilder.Entity<Inspection>().HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.ReviewedByUserID).OnDelete(DeleteBehavior.Restrict);

        // INSPECTION REVIEW INDEXES
        modelBuilder.Entity<Inspection>().HasIndex(i => i.ReviewedByUserID);

        modelBuilder.Entity<Inspection>().HasIndex(i => new{i.ReviewStatus, i.InspectionDate});
        // Equipment -> Alert
        modelBuilder.Entity<Alert>().HasOne<Equipment>().WithMany().HasForeignKey(a => a.EquipmentID).OnDelete(DeleteBehavior.Restrict);

        // RENTAL EQUIPMENT CONFIGURATION

        modelBuilder.Entity<RentalEquipment>(entity =>
        {
            entity.HasKey(r => r.RentalEquipmentID);

            entity.HasOne<Equipment>().WithMany().HasForeignKey(r => r.EquipmentID).OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.CreatedByUserID).OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.ReturnedByUserID).OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.EquipmentID).IsUnique().HasFilter("\"EndDate\" IS NULL");

            entity.HasIndex(r => r.StartDate);

            entity.HasIndex(r => r.EndDate);

            entity.Property(r => r.RentalRate).HasPrecision(18, 2);
        });

        // SMALL RENTAL CONFIGURATION

        modelBuilder.Entity<SmallRental>(entity =>
        {
            entity.HasKey(r => r.SmallRentalID);

            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.CreatedByUserID).OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.ReturnedByUserID).OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.RentalNumber).IsUnique().HasFilter("\"EndDate\" IS NULL");

            entity.HasIndex(r => r.StartDate);

            entity.HasIndex(r => r.EndDate);

            entity.Property(r => r.RentalRate).HasPrecision(18, 2);
        });

        // SMALL RENTAL ASSIGNMENT CONFIGURATION

        modelBuilder.Entity<SmallRentalAssignment>(entity =>
        {
            entity.HasKey(a => a.SmallRentalAssignmentID);

            entity.HasOne<SmallRental>().WithMany().HasForeignKey(a => a.SmallRentalID).OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Project>().WithMany().HasForeignKey(a => a.ProjectID).OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.AssignedByUserID).OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.RemovedByUserID).OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(a => a.SmallRentalID).IsUnique().HasFilter("\"RemovedDate\" IS NULL");

            entity.HasIndex(a => a.ProjectID);

            entity.HasIndex(a => new {a.SmallRentalID, a.AssignedDate}); 
        });

        // EQUIPMENT OWNERSHIP CONFIGURATION

        modelBuilder.Entity<Equipment>().Property(e => e.OwnershipType).HasDefaultValue("Owned");

        modelBuilder.Entity<Equipment>().Property(e => e.IsReturnedRental).HasDefaultValue(false);

        modelBuilder.Entity<Equipment>().HasIndex(e => e.OwnershipType);

        modelBuilder.Entity<Equipment>().HasIndex(e => e.IsReturnedRental);

        // USER MANAGEMENT CONFIGURATION

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FirstName).HasMaxLength(100).HasDefaultValue(string.Empty);

            entity.Property(u => u.LastName).HasMaxLength(100).HasDefaultValue(string.Empty);

            entity.Property(u => u.IsDeleted).HasDefaultValue(false);

            entity.HasIndex(u => u.IsDeleted);
        });
        // USER INVITATION CONFIGURATION

        modelBuilder.Entity<UserInvitation>(entity =>
        {
            entity.HasKey(x => x.UserInvitationID);

            entity.Property(x => x.UserID).IsRequired();

            entity.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);

            entity.Property(x => x.CreatedByUserID).IsRequired();

            // Employee receiving the invitation
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserID).OnDelete(DeleteBehavior.Restrict);

            // Administrator creating the invitation
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedByUserID).OnDelete(DeleteBehavior.Restrict);

            // Prevent duplicate invitation tokens
            entity.HasIndex(x => x.TokenHash).IsUnique();

            // Allow only one outstanding invitation per user
            entity.HasIndex(x => x.UserID).IsUnique().HasFilter("\"AcceptedAt\" IS NULL AND \"RevokedAt\" IS NULL");

            // Support historical invitation lookups
            entity.HasIndex(x => new
            {
                x.UserID,
                x.CreatedAt
            });

            // Support expiration lookups
            entity.HasIndex(x => x.ExpiresAt);

            // Support administrator accountability
            entity.HasIndex(x => x.CreatedByUserID);

            // Validate invitation timestamps
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_UserInvitation_Expiration", "\"ExpiresAt\" > \"CreatedAt\"");

                table.HasCheckConstraint("CK_UserInvitation_AcceptedAt", "\"AcceptedAt\" IS NULL OR " + "(\"AcceptedAt\" >= \"CreatedAt\" AND " + "\"AcceptedAt\" < \"ExpiresAt\")");

                table.HasCheckConstraint("CK_UserInvitation_RevokedAt", "\"RevokedAt\" IS NULL OR " + "\"RevokedAt\" >= \"CreatedAt\"");

                table.HasCheckConstraint("CK_UserInvitation_FinalState", "\"AcceptedAt\" IS NULL OR \"RevokedAt\" IS NULL");

                table.HasCheckConstraint("CK_UserInvitation_TokenHash", "length(\"TokenHash\") = 64");
            });
        });
        // ALERT CONFIGURATION

        modelBuilder.Entity<Alert>(entity =>
        {
            entity.Property(a => a.Severity).HasDefaultValue("Unclassified");

            // Inspection -> Alert

            entity.HasOne<Inspection>().WithMany().HasForeignKey(a => a.InspectionID).OnDelete(DeleteBehavior.Restrict);

            // Daily Inspection -> Alert

            entity.HasOne<DailyInspection>().WithMany().HasForeignKey(a => a.DailyID).OnDelete(DeleteBehavior.Restrict);

            // Employee resolving the alert

            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.ResolvedByUserID).OnDelete(DeleteBehavior.Restrict);

            // Prevent duplicate alerts for the same checklist response

            entity.HasIndex(a => a.DailyID).IsUnique();

            // Support automatic alert cleanup

            entity.HasIndex(a => new
            {
                a.Severity,
                a.CreatedAt
            });

            // Equipment alert history

            entity.HasIndex(a => new
            {
                a.EquipmentID,
                a.ResolvedAt
            });
        });
    }
}
