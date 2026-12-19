using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Responde.Models;

public class ReportFormViewModel
{
    [Required(ErrorMessage = "Please select the type of emergency.")]
    [Display(Name = "Type of emergency")]

    public int? EmergencyTypeId { get; set; }

    [Required(ErrorMessage = "Please enter the incident location.")]
    [StringLength(255, ErrorMessage = "Location must be 255 characters or fewer.")]
    [Display(Name = "Incident location")]
    public string IncidentLoc { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please tell us what you see.")]
    [StringLength(2000, ErrorMessage = "Description must be 2000 characters or fewer.")]
    [Display(Name = "Tell us what you see")]
    public string IncidentDescription { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Name must be 100 characters or fewer.")]
    [Display(Name = "Your name")]

    public string? ReporterName { get; set; }

    
    [Required(ErrorMessage = "Please enter a contact number.")]
    // Accepts 09171234567, 0917 123 4567, 0917-123-4567, +639171234567
    [RegularExpression(@"^(\+?63|0)9\d{2}[\s-]?\d{3}[\s-]?\d{4}$",
        ErrorMessage = "Please enter a valid mobile number (e.g. 0917 123 4567).")]
    [Display(Name = "Contact number")]
    
    public string ContactNumber { get; set; } = string.Empty;

    // Options for the dropdown; filled by the controller, never posted back
    [ValidateNever]
    public List<SelectListItem> EmergencyTypes { get; set; } = new();
}