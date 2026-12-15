using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfForm unit: <see cref="PdfForm"/>, <see cref="PdfFormField"/>, <see cref="PdfFormWidget"/>,
///     <see cref="PdfFormChoiceOption"/>, <see cref="PdfFormFieldType"/>, <see cref="PdfFormFieldFlags"/>, and the form
///     member of <see cref="PdfDocument"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written document (<see cref="FormTestFile"/>) whose objects, from number 10, are written
///     in PDF syntax, so the entry that produces each expected value is visible in the test. Page objects are 3 and up.
/// </remarks>
public class PdfFormTests
{
    /// <summary>
    ///     A widget rectangle and subtype, which makes a field dictionary a merged field and widget.
    /// </summary>
    private const string WidgetEntries = "/Subtype /Widget /Rect [100 700 200 720]";

    /// <summary>
    ///     The appearance dictionary of a check box with the on-state <c>Yes</c>.
    /// </summary>
    private const string YesAppearance = "/AP << /N << /Yes 99 0 R /Off 99 0 R >> >>";

    /// <summary>
    ///     Proves that a document without <c>/AcroForm</c>, or with one that is not a dictionary, has no form.
    /// </summary>
    [Fact]
    public void PdfForm_NoAcroForm_FormIsNotPresent()
    {
        // Arrange: a catalog without the entry and one whose entry is an integer
        using var without = FormTestFile.Open(null, []);
        using var wrongType = FormTestFile.Open("5", []);

        // Act / Assert: neither has a form, and the form is not null: it is not present and has no fields
        Assert.False(without.Form.IsPresent);
        Assert.False(wrongType.Form.IsPresent);
        Assert.Empty(without.Form.Fields);
        Assert.Empty(without.Form.TerminalFields);
        Assert.Empty(wrongType.Form.Issues);
        Assert.Null(without.Form.FindField("x"));
        Assert.False(without.Form.NeedAppearances);
    }

    /// <summary>
    ///     Proves that a form with an empty field array has no fields and no issues.
    /// </summary>
    [Fact]
    public void PdfForm_EmptyFields_NoFields()
    {
        // Arrange: a form with an empty /Fields array
        using var document = FormTestFile.Open("<< /Fields [] >>", []);

        // Act: read the form
        var form = document.Form;

        // Assert: nothing is listed and nothing is wrong
        Assert.Empty(form.Fields);
        Assert.Empty(form.RootFields);
        Assert.Empty(form.TerminalFields);
        Assert.Empty(form.Issues);
        Assert.False(form.IsTruncated);
        Assert.Equal((0, 0), (form.FilledFieldCount, form.SignedFieldCount));
    }

    /// <summary>
    ///     Proves that the field tree is flattened depth first, with the parent and children of the tree walked and the
    ///     full name built from the partial names.
    /// </summary>
    [Fact]
    public void PdfForm_Fields_TreeFlattened_ParentChildrenAndQualifiedNames()
    {
        // Arrange: person has a merged field and widget (name) and a group (address) with a field (city)
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R] >>",
            [
                "<< /T (person) /Kids [11 0 R 12 0 R] >>",
                $"<< /T (name) /FT /Tx /V (Ann) /Parent 10 0 R {WidgetEntries} >>",
                "<< /T (address) /Parent 10 0 R /Kids [13 0 R] >>",
                "<< /T (city) /FT /Tx /V (Oslo) /Parent 12 0 R >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: tree order, qualified names, and the tree links
        Assert.Equal(["person", "person.name", "person.address", "person.address.city"], form.Fields.Select(field => field.FullName).ToArray());
        Assert.Equal(["person"], form.RootFields.Select(field => field.FullName).ToArray());
        Assert.Equal(["person.name", "person.address.city"], form.TerminalFields.Select(field => field.FullName).ToArray());
        var person = form.Fields[0];
        var city = form.Fields[3];
        Assert.Null(person.Parent);
        Assert.Equal(["name", "address"], person.Children.Select(field => field.PartialName).ToArray());
        Assert.Same(form.Fields[2], city.Parent);
        Assert.False(person.IsTerminal);
        Assert.True(city.IsTerminal);
        Assert.Equal(new PdfObjectId(13, 0), city.ObjectId);
        Assert.Same(document.Resolve(new PdfReference(13, 0)), city.Dictionary);
        Assert.Empty(form.Issues);
    }

    /// <summary>
    ///     Proves that a field without a name takes the full name of its parent, and that its kids without names are
    ///     widgets.
    /// </summary>
    [Fact]
    public void PdfForm_PartialNameMissing_FullNameFromParents()
    {
        // Arrange: a has a nameless group under it with a named field and a widget kid
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R] >>",
            [
                "<< /T (a) /Kids [11 0 R] >>",
                "<< /Kids [12 0 R 13 0 R] >>",
                "<< /T (b) /FT /Tx >>",
                $"<< /Subtype /Widget /Rect [0 0 10 10] >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: the nameless node reports its parent's name; b is below it; the nameless kid is a widget of the group
        Assert.Equal(["a", "a", "a.b"], form.Fields.Select(field => field.FullName).ToArray());
        Assert.Null(form.Fields[1].PartialName);
        Assert.Empty(form.Fields[2].Widgets);
        Assert.Single(form.Fields[1].Widgets);
    }

    /// <summary>
    ///     Proves that buttons, text, choice, and signature fields are classified from the inherited type.
    /// </summary>
    [Fact]
    public void PdfForm_FieldTypes_ButtonsTextChoiceSignature_Classified()
    {
        // Arrange: one field of each type name
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (text) /FT /Tx >>",
            "<< /T (button) /FT /Btn >>",
            "<< /T (choice) /FT /Ch >>",
            "<< /T (signature) /FT /Sig >>",
        ]);

        // Act: read the form
        var types = document.Form.Fields.Select(field => field.FieldType).ToArray();

        // Assert: text, a check box (a button without flags), a list box (a choice without the combo flag), signature
        Assert.Equal([PdfFormFieldType.Text, PdfFormFieldType.CheckBox, PdfFormFieldType.ListBox, PdfFormFieldType.Signature], types);
        Assert.Equal("Tx", document.Form.Fields[0].RawFieldType!.Value);
    }

    /// <summary>
    ///     Proves that the button flags decide between push button, radio button, and check box, the push button flag
    ///     winning when both are set.
    /// </summary>
    [Fact]
    public void PdfForm_Button_Subtypes_PushCheckRadio()
    {
        // Arrange: a push button (bit 17), a radio button (bit 16), both, and a check box with other flags
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (push) /FT /Btn /Ff 65536 >>",
            "<< /T (radio) /FT /Btn /Ff 32768 >>",
            "<< /T (both) /FT /Btn /Ff 98304 >>",
            "<< /T (check) /FT /Btn /Ff 1 >>",
        ]);

        // Act: read the form
        var types = document.Form.Fields.Select(field => field.FieldType).ToArray();

        // Assert: the classification
        Assert.Equal([PdfFormFieldType.PushButton, PdfFormFieldType.RadioButton, PdfFormFieldType.PushButton, PdfFormFieldType.CheckBox], types);
    }

    /// <summary>
    ///     Proves that a choice field is a combo box when the combo flag is set and a list box otherwise.
    /// </summary>
    [Fact]
    public void PdfForm_Choice_ComboVersusList()
    {
        // Arrange: a combo box (bit 18) and a list box
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (combo) /FT /Ch /Ff 131072 >>",
            "<< /T (list) /FT /Ch /Ff 0 >>",
        ]);

        // Act: read the form
        var types = document.Form.Fields.Select(field => field.FieldType).ToArray();

        // Assert: the classification
        Assert.Equal([PdfFormFieldType.ComboBox, PdfFormFieldType.ListBox], types);
    }

    /// <summary>
    ///     Proves that a missing or unknown type reads as unknown, with the raw type name kept, and that a text value
    ///     still reads.
    /// </summary>
    [Fact]
    public void PdfForm_UnknownOrMissingType_Unknown()
    {
        // Arrange: a field with an unknown type name and a value, and one without a type
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (odd) /FT /Foo /V (x) >>",
            "<< /T (none) >>",
        ]);

        // Act: read the form
        var fields = document.Form.Fields;

        // Assert: unknown, with the raw type kept when there is one
        Assert.Equal(PdfFormFieldType.Unknown, fields[0].FieldType);
        Assert.Equal("Foo", fields[0].RawFieldType!.Value);
        Assert.Equal("x", fields[0].Value);
        Assert.Equal(PdfFormFieldType.Unknown, fields[1].FieldType);
        Assert.Null(fields[1].RawFieldType);
        Assert.Null(fields[1].Value);
        Assert.False(fields[1].HasValue);
    }

    /// <summary>
    ///     Proves that every defined flag bit is decoded, that undefined bits are kept, and that a negative signed value
    ///     reads as the unsigned value of the same bits.
    /// </summary>
    [Fact]
    public void PdfForm_Flags_Decoded_AllDefinedBits()
    {
        // Arrange: a field with every defined flag, one with a negative value, one with an out-of-range value
        var all = Enum.GetValues<PdfFormFieldFlags>().Aggregate(PdfFormFieldFlags.None, (combined, flag) => combined | flag);
        using var document = FormTestFile.OpenRoots(
        [
            $"<< /T (all) /FT /Tx /Ff {((uint)all).ToString(CultureInfo.InvariantCulture)} >>",
            "<< /T (negative) /FT /Tx /Ff -1 >>",
            "<< /T (high) /FT /Tx /Ff -2147483648 >>",
            "<< /T (huge) /FT /Tx /Ff 4294967296 >>",
            "<< /T (some) /FT /Tx /Ff 12291 >>",
        ]);

        // Act: read the flags
        var fields = document.Form.Fields;

        // Assert: the defined bits are at the positions of the standard
        Assert.Equal(1u << 12, (uint)PdfFormFieldFlags.Multiline);
        Assert.Equal(1u << 15, (uint)PdfFormFieldFlags.Radio);
        Assert.Equal(1u << 26, (uint)PdfFormFieldFlags.CommitOnSelChange);
        Assert.Equal(all, fields[0].Flags);
        Assert.Equal((PdfFormFieldFlags)uint.MaxValue, fields[1].Flags);
        Assert.Equal((PdfFormFieldFlags)0x80000000u, fields[2].Flags);
        Assert.Equal(PdfFormFieldFlags.None, fields[3].Flags);
        Assert.Equal(PdfFormFieldFlags.ReadOnly | PdfFormFieldFlags.Required | PdfFormFieldFlags.Multiline | PdfFormFieldFlags.Password, fields[4].Flags);
    }

    /// <summary>
    ///     Proves that the rich text flag of text fields and the radios-in-unison flag of radio buttons are one bit.
    /// </summary>
    [Fact]
    public void PdfForm_Flags_RichTextAndRadiosInUnison_SameBit()
    {
        // Arrange: a text field and a radio button with bit 26
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (rich) /FT /Tx /Ff 33554432 >>",
            "<< /T (unison) /FT /Btn /Ff 33587200 >>",
        ]);

        // Act: read the form
        var fields = document.Form.Fields;

        // Assert: one bit, two names
        Assert.Equal(PdfFormFieldFlags.RichText, PdfFormFieldFlags.RadiosInUnison);
        Assert.True(fields[0].Flags.HasFlag(PdfFormFieldFlags.RichText));
        Assert.True(fields[1].Flags.HasFlag(PdfFormFieldFlags.RadiosInUnison));
        Assert.Equal(PdfFormFieldType.RadioButton, fields[1].FieldType);
    }

    /// <summary>
    ///     Proves that the type, flags, value, default value, default appearance, quadding, options, and maximum
    ///     length are inherited from the ancestors of a field.
    /// </summary>
    [Fact]
    public void PdfForm_Inheritance_FtFfVDvDaQOptMaxLen_FromAncestors()
    {
        // Arrange: a parent text field with every attribute and a parent list with options, each with a kid
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 13 0 R] >>",
            [
                "<< /T (parent) /FT /Tx /Ff 4096 /V (inherited) /DV (default) /DA (/Helv 10 Tf 0 g) /Q 1 /MaxLen 12 /Kids [11 0 R] >>",
                "<< /T (kid) /Parent 10 0 R >>",
                "<< /T (unused) >>",
                "<< /T (list) /FT /Ch /Opt [(x) (y)] /V (y) /Kids [14 0 R] >>",
                "<< /T (item) /Parent 13 0 R >>",
            ]);

        // Act: read the kid fields
        var form = document.Form;
        var kid = form.FindField("parent.kid")!;
        var item = form.FindField("list.item")!;

        // Assert: everything comes from the parent
        Assert.Equal(PdfFormFieldType.Text, kid.FieldType);
        Assert.Equal(PdfFormFieldFlags.Multiline, kid.Flags);
        Assert.Equal("inherited", kid.Value);
        Assert.Equal("default", kid.DefaultValue);
        Assert.Equal("/Helv 10 Tf 0 g", kid.DefaultAppearance);
        Assert.Equal(1, kid.Quadding);
        Assert.Equal(12, kid.MaxLength);
        Assert.Same(form.Fields[0].RawValue, kid.RawValue);

        // Assert: the options and the value of a list reach its kid
        Assert.Equal(PdfFormFieldType.ListBox, item.FieldType);
        Assert.Equal(["x", "y"], item.Options.Select(option => option.ExportValue).ToArray());
        Assert.Equal(["y"], item.SelectedValues);
    }

    /// <summary>
    ///     Proves that an entry of a field overrides the inherited one, even when it is a zero.
    /// </summary>
    [Fact]
    public void PdfForm_Inheritance_ChildOverridesParent()
    {
        // Arrange: a parent with attributes and a kid that sets its own value, flags (zero), and quadding
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R] >>",
            [
                "<< /T (p) /FT /Tx /Ff 4096 /V (parent) /Q 1 /DA (parent da) /Kids [11 0 R] >>",
                "<< /T (c) /Parent 10 0 R /V (own) /Ff 0 /Q 2 /FT /Ch >>",
            ]);

        // Act: read the kid
        var kid = document.Form.FindField("p.c")!;

        // Assert: its own entries win; the default appearance it does not have is the parent's
        Assert.Equal(PdfFormFieldType.ListBox, kid.FieldType);
        Assert.Equal(PdfFormFieldFlags.None, kid.Flags);
        Assert.Equal(["own"], kid.SelectedValues);
        Assert.Equal(2, kid.Quadding);
        Assert.Equal("parent da", kid.DefaultAppearance);
    }

    /// <summary>
    ///     Proves that the default appearance and quadding of a field fall back to the form's, and that an invalid
    ///     quadding is ignored.
    /// </summary>
    [Fact]
    public void PdfForm_DefaultAppearanceAndQuadding_FallBackToForm()
    {
        // Arrange: a form with defaults, a field without, a field with its own, and a field with an invalid quadding
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 11 0 R 12 0 R] /DA (/Form 9 Tf) /Q 2 >>",
            [
                "<< /T (plain) /FT /Tx >>",
                "<< /T (own) /FT /Tx /DA (/Own 12 Tf) /Q 0 >>",
                "<< /T (bad) /FT /Tx /Q 7 >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: the form's values reach the field that has none
        Assert.Equal(("/Form 9 Tf", 2), (form.DefaultAppearance, form.Quadding));
        Assert.Equal(("/Form 9 Tf", 2), (form.Fields[0].DefaultAppearance, form.Fields[0].Quadding));
        Assert.Equal(("/Own 12 Tf", 0), (form.Fields[1].DefaultAppearance, form.Fields[1].Quadding));
        Assert.Equal(2, form.Fields[2].Quadding);
    }

    /// <summary>
    ///     Proves that text values are decoded from a PDFDoc string, a UTF-16 string, and a stream.
    /// </summary>
    [Fact]
    public void PdfForm_TextValue_StringStreamAndUtf16_Decoded()
    {
        // Arrange: a literal string, a UTF-16BE hex string, a stream, and a field with an empty value
        using var document = FormTestFile.OpenRoots(
            [
                "<< /T (plain) /FT /Tx /V (Hello) >>",
                "<< /T (utf16) /FT /Tx /V <FEFF004800690021> >>",
                "<< /T (stream) /FT /Tx /V 30 0 R >>",
                "<< /T (empty) /FT /Tx /V () >>",
            ],
            more: builder => builder.Stream(30, string.Empty, Encoding.ASCII.GetBytes("<body>Rich</body>")));

        // Act: read the values
        var fields = document.Form.Fields;

        // Assert: decoded text; an empty string is a value that does not count as filled
        Assert.Equal(["Hello", "Hi!", "<body>Rich</body>", string.Empty], fields.Select(field => field.Value).ToArray());
        Assert.Equal([true, true, true, false], fields.Select(field => field.HasValue).ToArray());
        Assert.IsType<PdfStream>(fields[2].RawValue);
    }

    /// <summary>
    ///     Proves that the default value is read from a string and from an array.
    /// </summary>
    [Fact]
    public void PdfForm_DefaultValue_Read()
    {
        // Arrange: a text field and a list with a default array
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (text) /FT /Tx /DV (start) >>",
            "<< /T (list) /FT /Ch /DV [(a) (b)] >>",
        ]);

        // Act: read the form
        var fields = document.Form.Fields;

        // Assert: the text, and the first element of the array
        Assert.Equal("start", fields[0].DefaultValue);
        Assert.IsType<PdfString>(fields[0].RawDefaultValue);
        Assert.Equal("a", fields[1].DefaultValue);
        Assert.IsType<PdfArray>(fields[1].RawDefaultValue);
    }

    /// <summary>
    ///     Proves that the alternate name, the mapping name, and the maximum length are read, and that a missing or
    ///     negative maximum length is null.
    /// </summary>
    [Fact]
    public void PdfForm_TooltipMappingNameMaxLen_Read()
    {
        // Arrange: a field with all three and one with a negative maximum length
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (a) /FT /Tx /TU (Enter your name) /TM (name_export) /MaxLen 40 >>",
            "<< /T (b) /FT /Tx /MaxLen -3 >>",
        ]);

        // Act: read the form
        var fields = document.Form.Fields;

        // Assert: the values
        Assert.Equal(("Enter your name", "name_export", 40), (fields[0].AlternateName, fields[0].MappingName, fields[0].MaxLength));
        Assert.Equal((null, null, null), (fields[1].AlternateName, fields[1].MappingName, fields[1].MaxLength));
    }

    /// <summary>
    ///     Proves that a multiple-selection list gives every selected export value and its display text, including a
    ///     selected value that the options do not list.
    /// </summary>
    [Fact]
    public void PdfForm_ChoiceMultiSelect_ArrayValue_SelectedValuesAndDisplay()
    {
        // Arrange: a multiple-selection list (bit 22) with pair and string options and three selected values
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (colors) /FT /Ch /Ff 2097152 /Opt [[(r) (Red)] [(g) (Green)] (Blue)] /V [(r) (Blue) (Purple)] >>",
        ]);

        // Act: read the field
        var field = document.Form.Fields[0];

        // Assert: export values in order, their display texts, and the options
        Assert.Equal(PdfFormFieldType.ListBox, field.FieldType);
        Assert.True(field.Flags.HasFlag(PdfFormFieldFlags.MultiSelect));
        Assert.Equal(["r", "Blue", "Purple"], field.SelectedValues);
        Assert.Equal(["Red", "Blue", "Purple"], field.SelectedDisplayValues);
        Assert.Equal(
            [new PdfFormChoiceOption("r", "Red"), new PdfFormChoiceOption("g", "Green"), new PdfFormChoiceOption("Blue", "Blue")],
            field.Options);
        Assert.Equal("r", field.Value);
        Assert.True(field.HasValue);
        Assert.IsType<PdfArray>(field.RawValue);
    }

    /// <summary>
    ///     Proves that a combo box maps an export value to its display text, and that an option that is not a string or
    ///     a pair is skipped and reported.
    /// </summary>
    [Fact]
    public void PdfForm_ChoiceOpt_ExportVersusDisplayPairs_Mapped()
    {
        // Arrange: a combo box whose value is an export value, with a malformed option in the list
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (combo) /FT /Ch /Ff 131072 /Opt [[(r) (Red)] 5 [(g) (Green)]] /V (g) >>",
        ]);

        // Act: read the form
        var form = document.Form;
        var field = form.Fields[0];

        // Assert: the export value and its display text; the integer entry is reported and skipped
        Assert.Equal(PdfFormFieldType.ComboBox, field.FieldType);
        Assert.Equal(["g"], field.SelectedValues);
        Assert.Equal(["Green"], field.SelectedDisplayValues);
        Assert.Equal(2, field.Options.Count);
        var issue = Assert.Single(form.Issues);
        Assert.Equal(PdfIssueKind.FormDefect, issue.Kind);
        Assert.Contains("/Opt", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the value of an editable combo box that the options do not list is kept as it is.
    /// </summary>
    [Fact]
    public void PdfForm_ComboEditable_ValueNotInOpt_Kept()
    {
        // Arrange: an editable combo box (bits 18 and 19) with a typed value
        using var document = FormTestFile.OpenRoots(
        [
            "<< /T (combo) /FT /Ch /Ff 393216 /Opt [(a) (b)] /V (typed) >>",
        ]);

        // Act: read the field
        var field = document.Form.Fields[0];

        // Assert: the typed value is both the export value and the display text
        Assert.Equal(["typed"], field.SelectedValues);
        Assert.Equal(["typed"], field.SelectedDisplayValues);
        Assert.Equal("typed", field.Value);
    }

    /// <summary>
    ///     Proves that the on-state of a check box comes from the names of its appearances, and is its export value.
    /// </summary>
    [Fact]
    public void PdfForm_Checkbox_OnStateFromAppearanceNames_ExportValue()
    {
        // Arrange: a checked check box with the on-state Yes and one with a custom on-state, listed after Off
        using var document = FormTestFile.OpenRoots(
        [
            $"<< /T (agree) /FT /Btn /V /Yes /AS /Yes {YesAppearance} {WidgetEntries} >>",
            $"<< /T (custom) /FT /Btn /V /Accepted /AS /Accepted /AP << /N << /Off 99 0 R /Accepted 99 0 R >> >> {WidgetEntries} >>",
        ]);

        // Act: read the form
        var fields = document.Form.Fields;
        var agree = fields[0];
        var custom = fields[1];

        // Assert: the check boxes are on, with the on-state as export value, on the field and on the widget
        Assert.Equal(PdfFormFieldType.CheckBox, agree.FieldType);
        Assert.True(agree.IsChecked);
        Assert.Equal(("Yes", "Yes", true), (agree.ExportValue, agree.Value, agree.HasValue));
        var widget = Assert.Single(agree.Widgets);
        Assert.Equal(("Yes", "Yes", "Yes", true), (widget.OnState, widget.AppearanceState, widget.ExportValue, widget.IsChecked));
        Assert.Equal("Accepted", custom.ExportValue);
        Assert.Equal("Accepted", Assert.Single(custom.Widgets).OnState);
    }

    /// <summary>
    ///     Proves that a check box whose appearance state is Off is not checked and has no export value.
    /// </summary>
    [Fact]
    public void PdfForm_Checkbox_AsOff_NotChecked()
    {
        // Arrange: a check box that is off, with its on-state still in the appearances
        using var document = FormTestFile.OpenRoots(
        [
            $"<< /T (agree) /FT /Btn /V /Off /AS /Off {YesAppearance} {WidgetEntries} >>",
        ]);

        // Act: read the field
        var field = document.Form.Fields[0];

        // Assert: off; the widget still knows its on-state
        Assert.False(field.IsChecked);
        Assert.Null(field.ExportValue);
        Assert.Null(field.Value);
        Assert.False(field.HasValue);
        var widget = Assert.Single(field.Widgets);
        Assert.False(widget.IsChecked);
        Assert.Null(widget.ExportValue);
        Assert.Equal("Yes", widget.OnState);
    }

    /// <summary>
    ///     Proves that a widget without an appearance state follows the value of its field.
    /// </summary>
    [Fact]
    public void PdfForm_Checkbox_AsAbsent_FallsBackToFieldValue()
    {
        // Arrange: no /AS with the value Yes, with Off, without a value, and with the value Yes but no appearances
        using var document = FormTestFile.OpenRoots(
        [
            $"<< /T (on) /FT /Btn /V /Yes {YesAppearance} {WidgetEntries} >>",
            $"<< /T (off) /FT /Btn /V /Off {YesAppearance} {WidgetEntries} >>",
            $"<< /T (none) /FT /Btn {YesAppearance} {WidgetEntries} >>",
            $"<< /T (bare) /FT /Btn /V /Yes {WidgetEntries} >>",
        ]);

        // Act: read the form
        var fields = document.Form.Fields;

        // Assert: only the fields whose value is Yes are on, with Yes as the export value
        Assert.Equal([true, false, false, true], fields.Select(field => field.IsChecked).ToArray());
        Assert.Equal([true, false, false, true], fields.Select(field => field.Widgets[0].IsChecked).ToArray());
        Assert.Equal(["Yes", null, null, "Yes"], fields.Select(field => field.ExportValue).ToArray());
        Assert.Null(fields[0].Widgets[0].AppearanceState);
    }

    /// <summary>
    ///     Proves that the on-state names of a radio button group are indexes into <c>/Opt</c>, which gives the export
    ///     values, and that the checked widget is the one whose appearance state is on.
    /// </summary>
    [Fact]
    public void PdfForm_Radio_KidsWithAsAndOpt_ExportValueFromOptIndex()
    {
        // Arrange: a radio group (bit 16) with /Opt and two widgets named 0 and 1, the second selected
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R] >>",
            [
                "<< /T (size) /FT /Btn /Ff 32768 /Opt [(Small) (Large)] /V /1 /Kids [11 0 R 12 0 R] >>",
                "<< /Parent 10 0 R /Subtype /Widget /Rect [10 10 20 20] /AS /Off /AP << /N << /0 99 0 R /Off 99 0 R >> >> >>",
                "<< /Parent 10 0 R /Subtype /Widget /Rect [30 10 40 20] /AS /1 /AP << /N << /1 99 0 R /Off 99 0 R >> >> >>",
            ]);

        // Act: read the group
        var field = document.Form.Fields[0];

        // Assert: the group is on with the export value Large, which the second widget has
        Assert.Equal(PdfFormFieldType.RadioButton, field.FieldType);
        Assert.Equal([new PdfFormChoiceOption("Small", "Small"), new PdfFormChoiceOption("Large", "Large")], field.Options);
        Assert.True(field.IsChecked);
        Assert.Equal(("Large", "Large"), (field.ExportValue, field.Value));
        Assert.Equal(2, field.Widgets.Count);
        Assert.Equal(("0", false, null), (field.Widgets[0].OnState, field.Widgets[0].IsChecked, field.Widgets[0].ExportValue));
        Assert.Equal(("1", true, "Large"), (field.Widgets[1].OnState, field.Widgets[1].IsChecked, field.Widgets[1].ExportValue));
    }

    /// <summary>
    ///     Proves that without <c>/Opt</c> the state name of a radio button is its export value, also when the field
    ///     has no value and only a widget says which button is on.
    /// </summary>
    [Fact]
    public void PdfForm_Radio_NoOpt_StateNameIsExportValue()
    {
        // Arrange: a group whose value names a state, and one without a value whose second widget is on
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 13 0 R] >>",
            [
                "<< /T (a) /FT /Btn /Ff 32768 /V /Choice2 /Kids [11 0 R 12 0 R] >>",
                "<< /Parent 10 0 R /Subtype /Widget /Rect [0 0 10 10] /AP << /N << /Choice1 99 0 R /Off 99 0 R >> >> >>",
                "<< /Parent 10 0 R /Subtype /Widget /Rect [20 0 30 10] /AP << /N << /Choice2 99 0 R /Off 99 0 R >> >> >>",
                "<< /T (b) /FT /Btn /Ff 32768 /Kids [14 0 R 15 0 R] >>",
                "<< /Parent 13 0 R /Subtype /Widget /Rect [0 0 10 10] /AS /Off /AP << /N << /Left 99 0 R /Off 99 0 R >> >> >>",
                "<< /Parent 13 0 R /Subtype /Widget /Rect [20 0 30 10] /AS /Right /AP << /N << /Right 99 0 R /Off 99 0 R >> >> >>",
            ]);

        // Act: read the form
        var form = document.Form;
        var valued = form.FindField("a")!;
        var viaWidget = form.FindField("b")!;

        // Assert: the value picks the widget whose on-state it names
        Assert.Equal("Choice2", valued.ExportValue);
        Assert.Equal([false, true], valued.Widgets.Select(widget => widget.IsChecked).ToArray());
        Assert.Equal("Choice2", valued.Widgets[1].ExportValue);

        // Assert: a group without a value is on through its widget
        Assert.True(viaWidget.IsChecked);
        Assert.Equal("Right", viaWidget.ExportValue);
    }

    /// <summary>
    ///     Proves that the page, rectangle, flags, and captions of widgets are read, with the display rectangle in the
    ///     space of the page.
    /// </summary>
    [Fact]
    public void PdfForm_Widgets_PageIndexRectangleFlagsAndCaptions_Read()
    {
        // Arrange: a push button on the second page with a normalized rectangle, flags, and captions
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R] >>",
            [
                "<< /T (go) /FT /Btn /Ff 65536 /Subtype /Widget /Rect [200 720 100 700] /P 4 0 R /F 4 /MK << /CA (Go) /RC (Over) /AC (Down) >> >>",
            ],
            ["", "10 0 R"]);

        // Act: read the widget
        var field = document.Form.Fields[0];
        var widget = Assert.Single(field.Widgets);

        // Assert: page, rectangles (page space y-up, display space y-down), flags, and captions
        Assert.Equal(1, widget.PageIndex);
        Assert.Equal(new PdfRectangle(100, 700, 200, 720), widget.Rectangle);
        Assert.Equal(new PdfDisplayRectangle(100, 72, 100, 20), widget.DisplayRectangle);
        Assert.Equal(PdfAnnotationFlags.Print, widget.Flags);
        Assert.Equal(("Go", "Over", "Down"), (widget.NormalCaption, widget.RolloverCaption, widget.AlternateCaption));
        Assert.Same(field, widget.Field);
        Assert.Equal(PdfFormFieldType.PushButton, field.FieldType);
        Assert.Null(field.Value);
    }

    /// <summary>
    ///     Proves that a widget without a page entry is placed on the page that lists it as an annotation, and that one
    ///     no page lists has no page, display rectangle, or annotation.
    /// </summary>
    [Fact]
    public void PdfForm_Widget_PageFromAnnotsScan_WhenNoP()
    {
        // Arrange: a widget the second page lists, one no page lists, and one whose /P names no page
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 11 0 R 12 0 R] >>",
            [
                $"<< /T (listed) /FT /Tx {WidgetEntries} >>",
                $"<< /T (orphan) /FT /Tx {WidgetEntries} >>",
                $"<< /T (stray) /FT /Tx {WidgetEntries} /P 12 0 R >>",
            ],
            ["", "10 0 R"]);

        // Act: read the widgets
        var widgets = document.Form.Fields.Select(field => Assert.Single(field.Widgets)).ToArray();

        // Assert: the scan finds the listed one only
        Assert.Equal([1, null, null], widgets.Select(widget => widget.PageIndex).ToArray());
        Assert.NotNull(widgets[0].DisplayRectangle);
        Assert.Null(widgets[1].DisplayRectangle);
        Assert.Null(widgets[1].GetAnnotation());
    }

    /// <summary>
    ///     Proves that a dictionary that is both field and widget gives one widget that is the field dictionary.
    /// </summary>
    [Fact]
    public void PdfForm_Widget_MergedFieldAndWidget_OneWidget()
    {
        // Arrange: a merged field and widget, and a field with no widget at all
        using var document = FormTestFile.OpenRoots(
        [
            $"<< /T (merged) /FT /Tx {WidgetEntries} >>",
            "<< /T (hidden) /FT /Tx >>",
        ]);

        // Act: read the form
        var fields = document.Form.Fields;

        // Assert: the widget is the field's own dictionary and object
        var widget = Assert.Single(fields[0].Widgets);
        Assert.Same(fields[0].Dictionary, widget.Dictionary);
        Assert.Equal(fields[0].ObjectId, widget.ObjectId);
        Assert.Empty(fields[1].Widgets);
    }

    /// <summary>
    ///     Proves that fields are found by full name and widgets by object identifier.
    /// </summary>
    [Fact]
    public void PdfForm_FindFieldAndFindWidget_Lookup()
    {
        // Arrange: a group with a field with a widget kid, and a duplicate name
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 13 0 R] >>",
            [
                "<< /T (person) /Kids [11 0 R] >>",
                "<< /T (name) /Parent 10 0 R /FT /Tx /Kids [12 0 R] >>",
                $"<< /Parent 11 0 R {WidgetEntries} >>",
                "<< /T (person) /FT /Tx >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: found by qualified name, the first of two equal names wins, an unknown name is null
        Assert.Same(form.Fields[1], form.FindField("person.name"));
        Assert.Same(form.Fields[0], form.FindField("person"));
        Assert.Null(form.FindField("person.nobody"));
        Assert.Throws<ArgumentNullException>(() => form.FindField(null!));

        // Assert: the widget by its object; another object is not a widget
        var widget = Assert.Single(form.Fields[1].Widgets);
        Assert.Same(widget, form.FindWidget(new PdfObjectId(12, 0)));
        Assert.Null(form.FindWidget(new PdfObjectId(11, 0)));
    }

    /// <summary>
    ///     Proves that the annotation of a widget is the entry of the page's annotation list with the same dictionary.
    /// </summary>
    [Fact]
    public void PdfForm_Widget_GetAnnotation_ReturnsPageAnnotation()
    {
        // Arrange: two annotations on the page, the second one a field's widget
        using var document = FormTestFile.Open(
            "<< /Fields [11 0 R] >>",
            [
                "<< /Subtype /Text /Rect [0 0 5 5] >>",
                $"<< /T (f) /FT /Tx {WidgetEntries} /P 3 0 R >>",
            ],
            ["10 0 R 11 0 R"]);

        // Act: read the annotation of the widget
        var widget = Assert.Single(document.Form.Fields[0].Widgets);
        var annotation = widget.GetAnnotation();

        // Assert: the page's second annotation
        Assert.NotNull(annotation);
        Assert.Equal(1, annotation.Index);
        Assert.Equal("Widget", annotation.Subtype!.Value);
        Assert.Same(widget.Dictionary, annotation.Dictionary);
    }

    /// <summary>
    ///     Proves that the form-level entries are read: need appearances, default appearance, default resources, and
    ///     signature flags.
    /// </summary>
    [Fact]
    public void PdfForm_NeedAppearancesDaDrSigFlags_Read()
    {
        // Arrange: a form with every entry, and one with none
        using var full = FormTestFile.Open(
            "<< /Fields [] /NeedAppearances true /DA (/Helv 0 Tf 0 g) /Q 1 /DR << /Font << /Helv 5 0 R >> >> /SigFlags 3 >>",
            []);
        using var bare = FormTestFile.Open("<< /Fields [] >>", []);

        // Act: read the forms
        var form = full.Form;
        var plain = bare.Form;

        // Assert: the entries
        Assert.True(form.NeedAppearances);
        Assert.Equal("/Helv 0 Tf 0 g", form.DefaultAppearance);
        Assert.Equal(1, form.Quadding);
        Assert.NotNull(form.DefaultResources!.Get("Font"));
        Assert.Equal(3, form.SignatureFlags);
        Assert.Same(full.Catalog.Get<PdfDictionary>("AcroForm", full), form.Dictionary);

        // Assert: the defaults
        Assert.False(plain.NeedAppearances);
        Assert.Null(plain.DefaultAppearance);
        Assert.Equal(0, plain.Quadding);
        Assert.Null(plain.DefaultResources);
        Assert.Equal(0, plain.SignatureFlags);
    }

    /// <summary>
    ///     Proves that the filled count includes text, choice, and checked button fields and excludes push buttons,
    ///     signature fields, empty fields, and groups, and that signatures are counted separately.
    /// </summary>
    [Fact]
    public void PdfForm_FilledFieldCount_ExcludesButtonsAndSignatures()
    {
        // Arrange: a filled and an empty text field, an on and an off check box, a push button, a combo box, a signed
        // and an unsigned signature field, and a group with a value that is not terminal
        using var document = FormTestFile.Open(
            $"<< /Fields [{FormTestFile.Roots(9)}] >>",
            [
                "<< /T (text) /FT /Tx /V (x) >>",
                "<< /T (blank) /FT /Tx >>",
                "<< /T (on) /FT /Btn /V /Yes >>",
                "<< /T (off) /FT /Btn /V /Off >>",
                "<< /T (push) /FT /Btn /Ff 65536 /V (ignored) >>",
                "<< /T (combo) /FT /Ch /Ff 131072 /V (a) >>",
                "<< /T (signed) /FT /Sig /V << /Type /Sig /Filter /Adobe.PPKLite >> >>",
                "<< /T (unsigned) /FT /Sig >>",
                "<< /T (group) /V (group value) /Kids [19 0 R] >>",
                "<< /T (leaf) /FT /Tx >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: the text, the on check box, the combo box, and the leaf that inherits the group's value are filled
        // one signature is signed
        Assert.Equal(4, form.FilledFieldCount);
        Assert.Equal(1, form.SignedFieldCount);
        Assert.Equal(10, form.Fields.Count);
        Assert.Equal(9, form.TerminalFields.Count);
        Assert.Equal("group value", form.FindField("group.leaf")!.Value);
        Assert.Null(form.FindField("push")!.Value);
        Assert.True(form.FindField("signed")!.HasValue);
        Assert.False(form.FindField("unsigned")!.HasValue);
    }

    /// <summary>
    ///     Proves that a cycle in the kids of fields is walked once and reported.
    /// </summary>
    [Fact]
    public void PdfForm_KidsCycle_VisitedOnceAndReported()
    {
        // Arrange: a lists b, and b lists a again
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R] >>",
            [
                "<< /T (a) /Kids [11 0 R] >>",
                "<< /T (b) /Parent 10 0 R /Kids [10 0 R] >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: each field once, and a defect that names the repeated entry
        Assert.Equal(["a", "a.b"], form.Fields.Select(field => field.FullName).ToArray());
        var issue = Assert.Single(form.Issues);
        Assert.Equal(PdfIssueKind.FormDefect, issue.Kind);
        Assert.Contains("already listed", issue.Message, StringComparison.Ordinal);
        Assert.False(form.IsTruncated);
    }

    /// <summary>
    ///     Proves that a field that is its own parent, a root listed twice, and a kid shared by two parents do not
    ///     loop: the parent comes from the walk, not from <c>/Parent</c>.
    /// </summary>
    [Fact]
    public void PdfForm_SelfParentAndSharedKids_NoLoop()
    {
        // Arrange: a names itself as parent and is listed twice; a and b share the kid c
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 10 0 R 11 0 R] >>",
            [
                "<< /T (a) /Parent 10 0 R /Kids [12 0 R] >>",
                "<< /T (b) /Kids [12 0 R] >>",
                "<< /T (c) /FT /Tx /Parent 11 0 R >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: c belongs to a only; the repeats are reported
        Assert.Equal(["a", "a.c", "b"], form.Fields.Select(field => field.FullName).ToArray());
        Assert.Null(form.Fields[0].Parent);
        Assert.Same(form.Fields[0], form.Fields[1].Parent);
        Assert.Equal(2, form.Issues.Count);
        Assert.All(form.Issues, issue => Assert.Equal(PdfIssueKind.FormDefect, issue.Kind));
    }

    /// <summary>
    ///     Proves that fields nested deeper than the limit are not read and that the limit is reported.
    /// </summary>
    [Fact]
    public void PdfForm_DepthBeyondLimit_TruncatedWithLimitIssue()
    {
        // Arrange: a chain of 70 fields, each the only kid of the one before
        const int length = 70;
        var objects = Enumerable.Range(0, length)
            .Select(index => index < length - 1
                ? $"<< /T (n{index}) /Kids [{FormTestFile.FirstObject + index + 1} 0 R] >>"
                : $"<< /T (n{index}) /FT /Tx >>")
            .ToArray();
        using var document = FormTestFile.Open("<< /Fields [10 0 R] >>", objects);

        // Act: read the form
        var form = document.Form;

        // Assert: 64 levels were read and the limit is reported
        Assert.Equal(PdfForm.MaxDepth, form.Fields.Count);
        Assert.True(form.IsTruncated);
        var issue = Assert.Single(form.Issues);
        Assert.Equal(PdfIssueKind.LimitReached, issue.Kind);
        Assert.Equal(("FormFieldDepth", 64L), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that no more fields than the limit are read and that the limit is reported.
    /// </summary>
    [Fact]
    public void PdfForm_FieldCountBeyondLimit_TruncatedWithLimitIssue()
    {
        // Arrange: one more root field than the limit
        var objects = Enumerable.Range(0, PdfForm.MaxFields + 1).Select(index => $"<< /T (f{index}) /FT /Tx >>").ToArray();
        using var document = FormTestFile.OpenRoots(objects);

        // Act: read the form
        var form = document.Form;

        // Assert: the limit of fields were read, and the limit is reported
        Assert.Equal(PdfForm.MaxFields, form.Fields.Count);
        Assert.True(form.IsTruncated);
        var issue = Assert.Single(form.Issues);
        Assert.Equal(("FormFields", (long)PdfForm.MaxFields), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that a huge array of junk entries is examined only up to the limit, one entry at a time, and that the
    ///     issues stay bounded.
    /// </summary>
    [Fact]
    public void PdfForm_HugeKidsArray_NotQueuedWhole()
    {
        // Arrange: a field whose kids are 300,000 null objects
        var kids = string.Join(' ', Enumerable.Repeat("null", PdfForm.MaxEntries + 100_000));
        using var document = FormTestFile.OpenRoots([$"<< /T (junk) /Kids [{kids}] >>"]);

        // Act: read the form
        var form = document.Form;

        // Assert: the one field, the entries limit reported, and the issue list bounded
        Assert.Single(form.Fields);
        Assert.True(form.IsTruncated);
        Assert.Contains(form.Issues, issue => issue.LimitName == "FormEntries");
        Assert.True(form.Issues.Count <= PdfForm.MaxIssues + 2);
    }

    /// <summary>
    ///     Proves that a value longer than the limit is cut and a list of options longer than the limit is cut, and that
    ///     both are reported.
    /// </summary>
    [Fact]
    public void PdfForm_HugeOptAndValue_BoundedAndReported()
    {
        // Arrange: a text field with a value one character too long and a combo box with 10,010 options
        var huge = new string('a', PdfForm.MaxValueLength + 1);
        var options = string.Join(' ', Enumerable.Range(0, PdfForm.MaxOptions + 10).Select(index => $"(o{index})"));
        using var document = FormTestFile.OpenRoots(
        [
            $"<< /T (text) /FT /Tx /V ({huge}) >>",
            $"<< /T (combo) /FT /Ch /Ff 131072 /Opt [{options}] /V (o5) >>",
        ]);

        // Act: read the form
        var form = document.Form;

        // Assert: the cut value and options, and both limits reported
        Assert.Equal(PdfForm.MaxValueLength, form.Fields[0].Value!.Length);
        Assert.Equal(PdfForm.MaxOptions, form.Fields[1].Options.Count);
        Assert.Equal(["o5"], form.Fields[1].SelectedValues);
        Assert.True(form.IsTruncated);
        Assert.Equal(["FormOptions", "FormValueLength"], form.Issues.Select(issue => issue.LimitName).Order(StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    ///     Proves that a name value (a text field value or a button state) longer than the limit is cut and reported,
    ///     like a string value.
    /// </summary>
    [Fact]
    public void PdfForm_HugeNameValue_CutAndReported()
    {
        // Arrange: a text field whose value is a name one character too long, and a check box state of the same kind
        var huge = new string('a', PdfForm.MaxValueLength + 1);
        using var document = FormTestFile.OpenRoots(
        [
            $"<< /T (text) /FT /Tx /V /{huge} >>",
            $"<< /T (check) /FT /Btn /V /{huge} >>",
        ]);

        // Act: read the form
        var form = document.Form;

        // Assert: both are cut to the limit and the limit is reported once
        Assert.Equal(PdfForm.MaxValueLength, form.Fields[0].Value!.Length);
        Assert.Equal(PdfForm.MaxValueLength, form.Fields[1].ButtonState!.Length);
        Assert.True(form.IsTruncated);
        var issue = Assert.Single(form.Issues);
        Assert.Equal(("FormValueLength", (long)PdfForm.MaxValueLength), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that a partial name longer than the limit and a full name longer than its limit are cut and reported.
    /// </summary>
    [Fact]
    public void PdfForm_LongNames_CutAndReported()
    {
        // Arrange: a root field with a partial name one character too long, and a chain of five fields whose full
        // name (5 x 1,000 characters and 4 periods) is over 4,096 characters
        var tooLong = new string('p', PdfForm.MaxPartialNameLength + 1);
        var part = new string('n', 1_000);
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 11 0 R] >>",
            [
                $"<< /T ({tooLong}) /FT /Tx >>",
                $"<< /T ({part}) /Kids [12 0 R] >>",
                $"<< /T ({part}) /Kids [13 0 R] >>",
                $"<< /T ({part}) /Kids [14 0 R] >>",
                $"<< /T ({part}) /Kids [15 0 R] >>",
                $"<< /T ({part}) /FT /Tx >>",
            ]);

        // Act: read the form
        var form = document.Form;

        // Assert: the partial name is cut, the full name is cut, and each limit is reported by name
        Assert.Equal(PdfForm.MaxPartialNameLength, form.Fields[0].PartialName!.Length);
        Assert.Equal(PdfForm.MaxFullNameLength, form.Fields[^1].FullName.Length);
        Assert.True(form.IsTruncated);
        Assert.Equal(
            ["FormFullNameLength", "FormNameLength"],
            form.Issues.Select(issue => issue.LimitName).Order(StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    ///     Proves that no more widgets than the limit are read for one field and that the limit is reported.
    /// </summary>
    [Fact]
    public void PdfForm_WidgetCountBeyondLimit_TruncatedWithLimitIssue()
    {
        // Arrange: a field whose kids are one more widget than the limit
        var widgets = string.Join(' ', Enumerable.Repeat($"<< {WidgetEntries} >>", PdfForm.MaxWidgetsPerField + 1));
        using var document = FormTestFile.OpenRoots([$"<< /T (many) /FT /Tx /Kids [{widgets}] >>"]);

        // Act: read the form
        var form = document.Form;

        // Assert: the limit of widgets were read, and the limit is reported
        Assert.Equal(PdfForm.MaxWidgetsPerField, Assert.Single(form.Fields).Widgets.Count);
        Assert.True(form.IsTruncated);
        var issue = Assert.Single(form.Issues);
        Assert.Equal(("FormWidgets", (long)PdfForm.MaxWidgetsPerField), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that the search of page annotations for the page of a widget stops at the limit and reports it.
    /// </summary>
    [Fact]
    public void PdfForm_AnnotationScanBeyondLimit_StoppedAndReported()
    {
        // Arrange: a widget without a page entry, and a page that lists one more junk annotation than the limit
        // before the widget
        var junk = string.Join(' ', Enumerable.Repeat("null", PdfForm.MaxAnnotationScanEntries));
        using var document = FormTestFile.OpenRoots(
            [$"<< /T (late) /FT /Tx {WidgetEntries} >>"],
            pageAnnotations: $"{junk} 10 0 R");
        var widget = Assert.Single(document.Form.Fields[0].Widgets);

        // Act: ask for the page of the widget, which starts the search
        var pageIndex = widget.PageIndex;

        // Assert: the widget was not reached, so it has no page, and the limit is reported
        Assert.Null(pageIndex);
        Assert.True(document.Form.IsTruncated);
        var issue = Assert.Single(document.Form.Issues);
        Assert.Equal(("FormAnnotationScan", (long)PdfForm.MaxAnnotationScanEntries), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that entries of the wrong type and dangling references are skipped and reported, and that damaged
    ///     attributes read as absent.
    /// </summary>
    [Fact]
    public void PdfForm_MalformedEntries_WrongTypesDanglingRefs_SkippedAndReported()
    {
        // Arrange: roots that are a good field, a dangling reference, an integer, and a string; the good field has an
        // integer value, a non-array /Opt and /Kids, a negative maximum length, and a string for flags
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 99 0 R 42 (str)] >>",
            ["<< /T (ok) /FT /Tx /V 5 /Opt 3 /Kids 7 /MaxLen -4 /Ff (x) >>"]);

        // Act: read the form
        var form = document.Form;
        var field = Assert.Single(form.Fields);

        // Assert: the damaged attributes are absent
        Assert.Null(field.Value);
        Assert.False(field.HasValue);
        Assert.Null(field.MaxLength);
        Assert.Equal(PdfFormFieldFlags.None, field.Flags);
        Assert.Empty(field.Options);

        // Assert: one defect each for the three bad roots, the value, and the kids
        Assert.Equal(5, form.Issues.Count);
        Assert.All(form.Issues, issue => Assert.Equal(PdfIssueKind.FormDefect, issue.Kind));
        Assert.False(form.IsTruncated);
    }

    /// <summary>
    ///     Proves that a form whose field list is missing or is not an array has no fields and reports it.
    /// </summary>
    [Fact]
    public void PdfForm_FieldsNotArray_NoFieldsAndIssue()
    {
        // Arrange: a form whose /Fields is an integer and one without the entry
        using var wrongType = FormTestFile.Open("<< /Fields 5 /NeedAppearances true >>", []);
        using var missing = FormTestFile.Open("<< >>", []);

        // Act: read the forms
        var form = wrongType.Form;
        var bare = missing.Form;

        // Assert: no fields and a defect; the form-level entries are still read
        Assert.Empty(form.Fields);
        Assert.Equal(PdfIssueKind.FormDefect, Assert.Single(form.Issues).Kind);
        Assert.True(form.NeedAppearances);
        Assert.Empty(bare.Fields);
        Assert.Equal(PdfIssueKind.FormDefect, Assert.Single(bare.Issues).Kind);
    }

    /// <summary>
    ///     Proves that a disposed document throws instead of answering, for the form and for what depends on the document.
    /// </summary>
    [Fact]
    public void PdfForm_DisposedDocument_ThrowsObjectDisposedException()
    {
        // Arrange: a document with a widget that names its page, and the form read before disposing
        var document = FormTestFile.OpenRoots([$"<< /T (f) /FT /Tx {WidgetEntries} /P 3 0 R >>"]);
        var form = document.Form;
        var widget = form.Fields[0].Widgets[0];

        // Act: dispose the document
        document.Dispose();

        // Assert: a new access to the form throws, and so does the lookup of the widget's page
        Assert.Throws<ObjectDisposedException>(() => document.Form);
        Assert.Throws<ObjectDisposedException>(() => widget.PageIndex);
        Assert.Equal("f", form.FindField("f")!.FullName);
    }

    /// <summary>
    ///     Proves that the form is read once: the same instance is returned and later catalog edits are not followed.
    /// </summary>
    [Fact]
    public void PdfForm_Cached_SameInstanceOnSecondAccess()
    {
        // Arrange: a created document whose catalog gets a form before the first access
        using var document = AnnotationTestFile.CreateDocument(1);
        document.Catalog.Add("AcroForm", new PdfDictionary { ["Fields"] = new PdfArray() });

        // Act: read the form, then edit the catalog and read it again
        var first = document.Form;
        document.Catalog.Remove("AcroForm");
        document.Catalog.Add("AcroForm", new PdfDictionary { ["Fields"] = new PdfArray(), ["NeedAppearances"] = PdfBoolean.True });
        var second = document.Form;

        // Assert: the snapshot is the same instance and does not follow the edit
        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.False(first.NeedAppearances);
    }
}
