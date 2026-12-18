namespace Responde.Models;

public enum UserRole
{
    Dispatcher,
    Responder,
    Admin
}

// Kanban columns on the dispatcher Incidents board
public enum ReportStatus
{
    Submitted,   // new | Unverified | No Team assigned yet
    Verified,
    Dispatched, 
    InProgress,  // Team is en route or on scene
    Resolved,    
    FalseReport
}

public enum AssignmentStatus
{
    Assigned,
    EnRoute,
    OnScene,
    Completed,
    FalseReport
}

public enum TeamAvailability
{
    Available,
    Busy,
    Offline
}