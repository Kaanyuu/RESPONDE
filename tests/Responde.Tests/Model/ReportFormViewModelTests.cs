using Responde.Models;
using Responde.Tests.TestHelpers;

namespace Responde.Tests.Models;

public class ReportFormViewModelTests
{
    private static ReportFormViewModel ValidModel() => new()
    {
        EmergencyTypeId = 1,
        IncidentLoc = "Riverside St., Brgy. San Isidro",
        IncidentDescription = "Water is waist-deep and still rising.",
        ReporterName = "Ana Reyes",
        ContactNumber = "0917 234 8890"
    };

    [Fact]
    public void ValidReport_HasNoErrors()
    {
        Assert.Empty(ValidationHelper.Validate(ValidModel()));
    }

    [Fact]
    public void ReporterName_IsOptional()
    {
        var model = ValidModel();
        model.ReporterName = null;

        Assert.Empty(ValidationHelper.Validate(model));
    }

    // ---------- required fields ----------

    [Fact]
    public void MissingEmergencyType_IsRejected()
    {
        var model = ValidModel();
        model.EmergencyTypeId = null;

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.EmergencyTypeId)));
    }

    [Fact]
    public void MissingLocation_IsRejected()
    {
        var model = ValidModel();
        model.IncidentLoc = "";

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.IncidentLoc)));
    }

    [Fact]
    public void MissingDescription_IsRejected()
    {
        var model = ValidModel();
        model.IncidentDescription = "";

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.IncidentDescription)));
    }

    [Fact]
    public void MissingContactNumber_IsRejected()
    {
        var model = ValidModel();
        model.ContactNumber = "";

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.ContactNumber)));
    }

    // ---------- phone number format ----------

    [Theory]
    [InlineData("09171234567")]
    [InlineData("0917 123 4567")]
    [InlineData("0917-123-4567")]
    [InlineData("+639171234567")]
    [InlineData("639171234567")]
    public void ValidPhoneFormats_AreAccepted(string phone)
    {
        var model = ValidModel();
        model.ContactNumber = phone;

        Assert.False(ValidationHelper.Validate(model).HasErrorFor(nameof(model.ContactNumber)));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0917123456")]        // one digit short
    [InlineData("091712345678")]      // one digit too many
    [InlineData("08171234567")]       // mobile numbers start with 09
    [InlineData("12345678901")]       // not a Philippine mobile number
    [InlineData("0917 123 456a")]     // letter in the number
    [InlineData("0917 123 4567 89")]  // extra group
    public void InvalidPhoneFormats_AreRejected(string phone)
    {
        var model = ValidModel();
        model.ContactNumber = phone;

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.ContactNumber)));
    }

    // ---------- length limits ----------

    [Fact]
    public void Location_At255Characters_IsAccepted()
    {
        var model = ValidModel();
        model.IncidentLoc = new string('a', 255);

        Assert.False(ValidationHelper.Validate(model).HasErrorFor(nameof(model.IncidentLoc)));
    }

    [Fact]
    public void Location_Over255Characters_IsRejected()
    {
        var model = ValidModel();
        model.IncidentLoc = new string('a', 256);

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.IncidentLoc)));
    }

    [Fact]
    public void Description_Over2000Characters_IsRejected()
    {
        var model = ValidModel();
        model.IncidentDescription = new string('a', 2001);

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.IncidentDescription)));
    }

    [Fact]
    public void ReporterName_Over100Characters_IsRejected()
    {
        var model = ValidModel();
        model.ReporterName = new string('a', 101);

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.ReporterName)));
    }
}

// The dispatcher's edit form inherits the public form's rules
public class EditReportViewModelTests
{
    private static EditReportViewModel ValidModel() => new()
    {
        ReportId = 5,
        EmergencyTypeId = 1,
        IncidentLoc = "Purok 4, Brgy. Mabini",
        IncidentDescription = "Stranded family on the roof.",
        ContactNumber = "09171234567"
    };

    [Fact]
    public void ValidEdit_HasNoErrors()
    {
        Assert.Empty(ValidationHelper.Validate(ValidModel()));
    }

    [Fact]
    public void EditForm_UsesTheSamePhoneRule()
    {
        var model = ValidModel();
        model.ContactNumber = "not a number";

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.ContactNumber)));
    }

    [Fact]
    public void ReferenceCodeAndQuery_AreNotRequired()
    {
        var model = ValidModel();
        model.ReferenceCode = null;
        model.Query = null;

        Assert.Empty(ValidationHelper.Validate(model));
    }
}
