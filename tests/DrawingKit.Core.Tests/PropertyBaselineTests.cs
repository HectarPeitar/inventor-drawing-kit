using DrawingKit.Core;

namespace DrawingKit.Core.Tests;

public sealed class PropertyBaselineTests
{
    private static readonly Dictionary<string, string> PartBaseline = BaselineSettings.DefaultPart();

    private static Dictionary<string, string> Actual(params (string Property, string Value)[] values) =>
        values.ToDictionary(pair => pair.Property, pair => pair.Value);

    [Fact]
    public void PartNumberMismatchIsWrittenFromTheFilename()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Part Number", "26001-0000-001")),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Part Number");
        Assert.True(action.Write);
        Assert.Equal("26001-0000-000", action.Value);
    }

    [Fact]
    public void PartNumberAlreadyMatchingTheFilenameIsNotAnAction()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Part Number", "26001-0000-000")),
            PartBaseline);

        Assert.DoesNotContain(actions, candidate => candidate.Property == "Part Number");
    }

    [Fact]
    public void DocumentTypeOutsideTheBaselineIsWrittenFromTheBaseline()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Document Type", "DRAWING")),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Document Type");
        Assert.True(action.Write);
        Assert.Equal("PARTS DRAWING", action.Value);
    }

    [Fact]
    public void MissingDocumentTypeIsWrittenFromTheBaseline()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Document Type");
        Assert.True(action.Write);
        Assert.Equal("PARTS DRAWING", action.Value);
    }

    [Fact]
    public void DesignerIsFilledFromTheBaselineOnlyWhenEmpty()
    {
        var withDesigner = new Dictionary<string, string>(PartBaseline) { ["Designer"] = "RG" };
        var empty = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(),
            withDesigner);
        var action = Assert.Single(empty, candidate => candidate.Property == "Designer");
        Assert.True(action.Write);
        Assert.Equal("RG", action.Value);

        var named = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Designer", "AB")),
            withDesigner);
        Assert.DoesNotContain(named, candidate => candidate.Property == "Designer");
    }

    [Fact]
    public void ProjectIsDerivedFromThePartNumberPrefix()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0011-001.ipt",
            Actual(("Project", "2600")),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Project");
        Assert.True(action.Write);
        Assert.Equal("26001", action.Value);
    }

    [Fact]
    public void AProjectWithoutAPrefixIsReportedNotGuessed()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001.ipt",
            Actual(),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Project");
        Assert.False(action.Write);
        Assert.Contains("26001", action.Reason);
    }

    [Fact]
    public void UnreleasedStatusAndRevisionAreSetFromTheBaseline()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Status", ""), ("Revision Number", "")),
            PartBaseline);

        Assert.Equal("WorkInProgress", Assert.Single(actions, a => a.Property == "Status").Value);
        Assert.Equal("0", Assert.Single(actions, a => a.Property == "Revision Number").Value);
    }

    [Fact]
    public void PendingStatusIsNotReset()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Status", "Pending"), ("Revision Number", "0")),
            PartBaseline);

        var status = Assert.Single(actions, candidate => candidate.Property == "Status");
        Assert.False(status.Write);
        Assert.Contains("Pending", status.Reason);
        Assert.DoesNotContain(actions, candidate => candidate.Property == "Revision Number" && candidate.Write);
    }

    [Fact]
    public void ANonZeroRevisionIsNotReset()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Status", "WorkInProgress"), ("Revision Number", "A")),
            PartBaseline);

        Assert.DoesNotContain(actions, candidate => candidate.Property == "Status" && candidate.Write);
        var revision = Assert.Single(actions, candidate => candidate.Property == "Revision Number");
        Assert.False(revision.Write);
        Assert.Contains("A", revision.Reason);
    }

    [Fact]
    public void DescriptionIsWrittenFromTheDocumentType()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Title", "Overbelt magnet frame"), ("Description", "BASE PLATE")),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Description");
        Assert.True(action.Write);
        Assert.Equal("PARTS DRAWING", action.Value);
    }

    [Fact]
    public void AnEmptyTitleIsFilledFromTheBaselineTitle()
    {
        var baseline = new Dictionary<string, string>(PartBaseline) { ["Title"] = "POST 1" };
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Title", ""), ("Description", "PARTS DRAWING")),
            baseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Title");
        Assert.True(action.Write);
        Assert.Equal("POST 1", action.Value);
    }

    [Fact]
    public void ATitleThatDiffersFromTheBaselineIsKept()
    {
        var baseline = new Dictionary<string, string>(PartBaseline) { ["Title"] = "POST 1" };
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Title", "BASE PLATE"), ("Description", "PARTS DRAWING")),
            baseline);

        Assert.DoesNotContain(actions, candidate => candidate.Property == "Title");
    }

    [Fact]
    public void AnEmptyTitleWithoutABaselineTitleIsReported()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Title", ""), ("Description", "PARTS DRAWING")),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Title");
        Assert.False(action.Write);
        Assert.Contains("Title is empty", action.Reason);
    }

    [Fact]
    public void FinishOutsideTheVocabularyIsRefused()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Finish", "Blue")),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Finish");
        Assert.False(action.Write);
        Assert.Contains("Blue", action.Reason);
    }

    [Fact]
    public void OneOfTheEightFinishesIsAccepted()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Finish", "BARE")),
            PartBaseline);

        Assert.DoesNotContain(actions, candidate => candidate.Property == "Finish");
    }

    [Fact]
    public void EmptyMaterialIsRefused()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(("Material", "")),
            PartBaseline);

        var action = Assert.Single(actions, candidate => candidate.Property == "Material");
        Assert.False(action.Write);
    }

    [Fact]
    public void EmptyMaterialOnAnAssemblyIsNotAProblem()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Assembly,
            @"C:\jobs\26001-0010-001.iam",
            Actual(("Material", "")),
            BaselineSettings.DefaultAssembly());

        Assert.DoesNotContain(actions, candidate => candidate.Property == "Material");
    }

    [Fact]
    public void AFullyCorrectModelHasNoActions()
    {
        var actions = PropertyBaseline.Compare(
            DocumentKind.Part,
            @"C:\jobs\26001-0000-000.ipt",
            Actual(
                ("Part Number", "26001-0000-000"),
                ("Project", "26001"),
                ("Document Type", "PARTS DRAWING"),
                ("Title", "Overbelt magnet frame"),
                ("Description", "PARTS DRAWING"),
                ("Designer", "RG"),
                ("Status", "WorkInProgress"),
                ("Revision Number", "0"),
                ("Finish", "BARE"),
                ("Material", "S235JR")),
            PartBaseline);

        Assert.Empty(actions);
    }
}
