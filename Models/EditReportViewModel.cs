namespace Responde.Models;

public class EditReportViewModel : ReportFormViewModel
{
    public int ReportId { get; set; }

    public string? ReferenceCode { get; set; }

    public string? Query { get; set; }
}