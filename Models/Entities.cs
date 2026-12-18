using System.ComponentModel.DataAnnotations;

namespace Responde.Models;

// Lookup table for types of emergencies dropdown
public class EmergencyType
{
    public int EmergencyTypeId { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public ICollection<EmergencyReport> Reports { get; set; } = new List<EmergencyReport>();
}

public class RescueTeam
{
    public int TeamId { get; set; }

    [Required, MaxLength(100)]
    public string TeamName { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? TeamDescription { get; set; }

    public TeamAvailability AvailabilityStatus { get; set; } = TeamAvailability.Available;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<UserProfile> Members { get; set; } = new List<UserProfile>();
    public ICollection<RescueAssignment> Assignments { get; set; } = new List<RescueAssignment>();
}

// For Staff Only
public class UserProfile
{
    public Guid UserId { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    // Only set for Responders
    public int? TeamId { get; set; }
    public RescueTeam? Team { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class EmergencyReport
{
    public int ReportId { get; set; }

    [Required, MaxLength(32)]
    public string ReferenceCode { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReporterName { get; set; }

    [MaxLength(20)]
    public string? ContactNumber { get; set; }

    public int EmergencyTypeId { get; set; }
    public EmergencyType? EmergencyType { get; set; }

    [Required, MaxLength(255)]
    public string IncidentLoc { get; set; } = string.Empty;

    [Required]
    public string IncidentDescription { get; set; } = string.Empty;

    public ReportStatus Status { get; set; } = ReportStatus.Submitted;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<RescueAssignment> Assignments { get; set; } = new List<RescueAssignment>();
}

public class RescueAssignment
{
    public int AssignmentId { get; set; }

    public int ReportId { get; set; }
    public EmergencyReport? Report { get; set; }

    public int TeamId { get; set; }
    public RescueTeam? Team { get; set; }

    // Dispatcher Log
    public Guid AssignedBy { get; set; }

    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    // Saves timestamp when the alert modal pops up in responder side
    public DateTime? AcknowledgedAt { get; set; }

    public AssignmentStatus AssignmentStatus { get; set; } = AssignmentStatus.Assigned;

    public ICollection<OperationUpdate> Updates { get; set; } = new List<OperationUpdate>();
}

// History and Operations update
public class OperationUpdate
{
    public int UpdateId { get; set; }

    public int AssignmentId { get; set; }
    public RescueAssignment? Assignment { get; set; }

    public Guid UpdatedBy { get; set; }

    public AssignmentStatus OperationStatus { get; set; }

    public string? UpdateNotes { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public int AuditLogId { get; set; }

    public Guid? UserId { get; set; }

    [Required, MaxLength(100)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? EntityName { get; set; }

    [MaxLength(50)]
    public string? EntityId { get; set; }

    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}