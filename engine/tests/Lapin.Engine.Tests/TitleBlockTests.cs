using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Ifc;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Cde;
using Lapin.Platform.Documents;

namespace Lapin.Engine.Tests;

/// <summary>
/// Title blocks of the user's own (docs/plan-title-blocks.md, decision 340): the project's data and parameters, live text, the
/// template anchored in its corner on any paper, Lapin standard drawing exactly as before, the PDF, the DXF block with its
/// attributes, IFC's Lapin_ProjectInformation both ways, the commands.
/// </summary>
public sealed class TitleBlockTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-title-blocks").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Sheet(Fixture f, string paper = "A3", string name = "Plans", bool portrait = false) =>
        (string)f.Run("sheet.create", new JsonObject { ["name"] = name, ["paper"] = paper, ["orientation"] = portrait ? "portrait" : "landscape" })!["id"]!;

    static JsonObject Template(double w, double h, string anchor, params JsonNode[] items) =>
        new() { ["w"] = w, ["h"] = h, ["anchor"] = anchor, ["items"] = new JsonArray(items) };

    static JsonNode Text(double x, double y, string text, double h = 2.5) =>
        new JsonObject { ["type"] = "text", ["at"] = new JsonArray(x, y), ["text"] = text, ["h"] = h };

    static string Create(Fixture f, JsonObject template, string name = "Finnish") =>
        (string)f.Run("titleBlock.create", new JsonObject { ["name"] = name, ["template"] = template })!["id"]!;

    static List<string> Texts(Fixture f, string sheet) => Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens.SelectMany(p => p.Texts).Select(t => t.Text).ToList();

    static string PensHash(Fixture f, string sheet)
    {
        var sb = new StringBuilder();
        // The viewports' ids aside (new ones each run).
        foreach (var pen in Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens) sb.Append(Regex.Replace(pen.ToJson().ToJsonString(), "\"viewport\":\"[^\"]*\",", "")).Append('\n');
        return CdeTransmittal.Sha256(sb.ToString());
    }

    [Fact]
    public void Live_text_fills_tokens_from_the_project_the_sheet_and_the_system()
    {
        var f = F();
        f.Run("project.setInfo", new JsonObject { ["name"] = "Casa Popescu", ["number"] = "24/2026", ["designer"] = "Ciuntuc BIM Studio SRL", ["designerRegistration"] = "J2025031471009", ["author"] = "IC" });
        f.Run("project.setParameter", new JsonObject { ["key"] = "permitAuthority", ["label"] = "Permit authority", ["group"] = "site", ["value"] = "Primăria Huși" });
        f.Run("project.setParameter", new JsonObject { ["key"] = "handover", ["type"] = "date", ["value"] = "2026-12-01" });
        var a = Sheet(f, name: "Ground floor plan");
        Sheet(f, name: "Sections");
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = a, ["fields"] = new JsonObject { ["revision"] = "P02", ["muutos"] = "B" } });
        var tb = Create(f, Template(120, 40, "bottomRight",
            Text(2, 30, "Project: {project.name} · {project.number}"),
            Text(2, 25, "{project.designer}, {project.designerRegistration}"),
            Text(2, 20, "{project.permitAuthority} / {project.handover}"),
            Text(2, 15, "{sheet.number} {sheet.name} rev {sheet.revision} drawn {sheet.drawnBy}"),
            Text(2, 10, "Sheet {sheet.index} of {sheet.count} · {sheet.paper} · {sheet.size} · muutos {sheet.muutos}"),
            Text(2, 5, "{system.app} {system.printDate}")));
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = a, ["titleBlockId"] = tb });
        var texts = Texts(f, a);
        Assert.Contains("Project: Casa Popescu · 24/2026", texts);
        Assert.Contains("Ciuntuc BIM Studio SRL, J2025031471009", texts);
        Assert.Contains("Primăria Huși / 01.12.2026", texts);
        Assert.Contains("A-101 Ground floor plan rev P02 drawn IC", texts);
        Assert.Contains("Sheet 1 of 2 · A3 · 420 × 297 mm · muutos B", texts);
        Assert.Contains($"Lapin {DateTime.Now:dd.MM.yyyy}", texts);
        // Documents read the user's own parameters by the same key.
        Assert.Contains(new CoreDocumentFields().Fields(f.Session.Reader, new DocFormat("ro", "mm")).ToList(), x => x.Key == "project.permitAuthority" && x.Value == "Primăria Huși");
    }

    [Fact]
    public void A_sheet_fills_its_template_s_own_fields_and_the_project_information_stands_behind_them()
    {
        // Forum 90: a Finnish title block of the user's own, its fields from the project information and from the sheet.
        var f = F();
        f.Run("project.setInfo", new JsonObject
        {
            ["name"] = "Parikkaankatu 47", ["number"] = "001-2025", ["client"] = "As Oy Parikka", ["address"] = "Parikkaankatu 47, Helsinki",
            ["cadastral"] = "91-12-34-5", ["designer"] = "Arkkitehti Oy", ["author"] = "PK", ["checkedBy"] = "MV", ["phase"] = "valmistunut",
        });
        f.Run("project.setParameter", new JsonObject { ["key"] = "kortteli", ["label"] = "Kortteli", ["value"] = "12" });
        var a = Sheet(f, name: "Pohjapiirros");
        var tb = Create(f, Template(178, 95, "bottomRight",
            Text(2, 90, "{project.name} · {project.address} · {project.cadastral}"),
            Text(2, 80, "{project.client} / {project.designer} / {project.number} / {project.phase}"),
            Text(2, 70, "{sheet.name} {sheet.number} {sheet.scale}"),
            Text(2, 60, "Piirtäjä {sheet.drawnBy} · tark. {sheet.checkedBy} · rak. {sheet.client}"),
            Text(2, 50, "Laji [{sheet.piirustuslaji}] muutos [{sheet.muutos}]"),
            Text(2, 40, "Suunnittelija {sheet.designer} · kortteli {sheet.kortteli}")));
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = a, ["titleBlockId"] = tb });
        var texts = Texts(f, a);
        Assert.Contains("Parikkaankatu 47 · Parikkaankatu 47, Helsinki · 91-12-34-5", texts);
        Assert.Contains("As Oy Parikka / Arkkitehti Oy / 001-2025 / valmistunut", texts);
        Assert.Contains("Piirtäjä PK · tark. MV · rak. As Oy Parikka", texts);
        // A field of the sheet's own not typed yet prints empty, never as a placeholder; a sheet field named as a project
        // information field or parameter shows the project's until the sheet says otherwise.
        Assert.Contains("Laji [] muutos []", texts);
        Assert.Contains("Suunnittelija Arkkitehti Oy · kortteli 12", texts);
        Assert.Empty(TitleBlocks.Unknown(f.Session.Reader, f.Model.Get(a)!));

        // The sheet's properties list what it may type: the usual fields, then the template's own, with what prints when empty.
        var fields = ((JsonArray)f.Session.Query("sheet.titleBlockFields", new JsonObject { ["id"] = a })!["fields"]!).OfType<JsonObject>().ToList();
        string? Field(string key, string what) => (string?)fields.Single(x => (string?)x["key"] == key)[what];
        Assert.Equal(["project", "client", "drawnBy", "checkedBy", "approvedBy", "date", "phase", "revision", "status", "piirustuslaji", "muutos", "designer", "kortteli"],
            fields.Select(x => (string)x["key"]!));
        Assert.Equal("PK", Field("drawnBy", "otherwise"));
        Assert.Null(Field("drawnBy", "value"));
        Assert.Equal("Designer", Field("designer", "label"));
        Assert.Equal("Kortteli", Field("kortteli", "label"));
        Assert.Equal("piirustuslaji", Field("piirustuslaji", "label"));

        f.Run("sheet.titleBlock", new JsonObject { ["id"] = a, ["fields"] = new JsonObject { ["piirustuslaji"] = "Pohjapiirros", ["muutos"] = "A", ["drawnBy"] = "JL", ["designer"] = "Toinen Oy" } });
        texts = Texts(f, a);
        Assert.Contains("Laji [Pohjapiirros] muutos [A]", texts);
        Assert.Contains("Piirtäjä JL · tark. MV · rak. As Oy Parikka", texts);
        Assert.Contains("Suunnittelija Toinen Oy · kortteli 12", texts);
        fields = ((JsonArray)f.Session.Query("sheet.titleBlockFields", new JsonObject { ["id"] = a })!["fields"]!).OfType<JsonObject>().ToList();
        Assert.Equal("JL", Field("drawnBy", "value"));
        Assert.Equal("PK", Field("drawnBy", "otherwise"));
        Assert.Equal("Pohjapiirros", Field("piirustuslaji", "value"));
    }

    [Fact]
    public void A_parameter_nobody_has_prints_as_a_placeholder_and_the_check_says_so_an_empty_one_prints_nothing()
    {
        var f = F();
        var s = Sheet(f);
        var tb = Create(f, Template(100, 30, "bottomRight", Text(2, 20, "Client: {project.client}|"), Text(2, 10, "Permit {project.permitNumbr}")));
        f.Run("titleBlock.setDefault", new JsonObject { ["id"] = tb });
        var texts = Texts(f, s);
        Assert.Contains("Client: |", texts);
        Assert.Contains("Permit <project.permitNumbr>", texts);
        Assert.Equal(["project.permitNumbr"], TitleBlocks.Unknown(f.Session.Reader, f.Model.Get(s)!));
        var findings = CdeChecks.Builtin.Single(r => r.Id == "titleBlock").Run(new CdeCheckContext(f.Session.Reader, [f.Model.Get(s)!], null, CdeNaming.Of(f.Model))).ToList();
        Assert.Contains(findings, x => x.Message.Contains("project.permitNumbr"));
        Assert.Equal("Client: Popescu|", TitleBlocks.Fill("Client: {project.client}|", k => (true, "Popescu")));
        Assert.Equal(["project.client", "sheet.number"], TitleBlocks.Tokens("{project.client} – {{sheet.number}}"));
    }

    [Fact]
    public void A_template_sits_in_its_corner_of_the_frame_on_every_paper()
    {
        var f = F();
        var frame = new JsonObject { ["left"] = 20, ["top"] = 10, ["right"] = 10, ["bottom"] = 10 };
        var t = Template(100, 40, "bottomRight", Text(5, 5, "corner"));
        t["frame"] = frame;
        var tb = Create(f, t);
        f.Run("titleBlock.setDefault", new JsonObject { ["id"] = tb });
        foreach (var (paper, portrait, w, h) in new[] { ("A3", false, 420.0, 297.0), ("A1", false, 841.0, 594.0), ("A3", true, 297.0, 420.0) })
        {
            var s = Sheet(f, paper, portrait: portrait);
            var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!);
            var at = page.Pens.SelectMany(p => p.Texts).Single(x => x.Text == "corner").At;
            Assert.Equal(w - 10 - 100 + 5, at.X, 6);
            Assert.Equal(h - 10 - 5, at.Y, 6);
            var l = TitleBlocks.Layout(f.Model, f.Model.Get(s)!);
            Assert.Equal((20.0, 10.0, w - 10, h - 10), l.Frame);
            Assert.Equal((w - 110, h - 50, w - 10, h - 10), l.Block);
            // The frame drawn at its own margins; a schedule's page the frame less the block.
            Assert.Contains(page.Pens.Where(p => p.Layer == "FRAME").SelectMany(p => p.Segments), sg => sg.A.X == 20 && sg.A.Y == 10 && sg.B.X == w - 10);
            Assert.Equal((w - 30 - 4, h - 20 - 40 - 4), Sheets.FrameSize(f.Model, f.Model.Get(s)!));
        }
        // Top-left: the box at the frame's top-left corner, y up from its bottom.
        f.Run("titleBlock.update", new JsonObject { ["id"] = tb, ["template"] = Template(100, 40, "topLeft", Text(5, 5, "corner")) });
        var a1 = Sheet(f, "A1");
        Assert.Equal((10.0 + 5, 10.0 + 40 - 5), (Sheets.Compose(f.Session.Reader, f.Model.Get(a1)!).Pens.SelectMany(p => p.Texts).Single(x => x.Text == "corner").At is var p ? (p.X, p.Y) : default));
    }

    [Fact]
    public void A_sheet_from_before_draws_exactly_as_it_did_with_Lapin_standard()
    {
        // The hashes of the pens and the DXF as main drew them before title blocks of the user's own.
        var f = F();
        f.EveryLayerInPlans();
        f.Wall(0, 0, 10, 0);
        f.Wall(10, 0, 10, 6);
        // The walls hatched as they were then (decision 456 changed the brick's cut hatch, not the title blocks).
        f.LegacyHatches();
        // And fixed to the sheet, as a project of then draws them (decision 725 turns a new project's with its walls).
        f.ViewAlignedHatches();
        var expected = new Dictionary<string, (string Pens, string Dxf)>
        {
            // The A3's viewport title: its rule as long as the name prints, measured by the one text measure (TextMeasure,
            // audit 22.11.2026), not the PDF writer's rough table. The title block itself draws as it did (the A1's hashes hold).
            ["A3"] = ("badac0f7a1155e195f93c1cb33c6a10b090ff26f40d2c8a0201b517c72abd463", "a39dde3b9f2ac40cc262b0c3d757c7862db91fe8cf0a248215592f73bb8cbbd8"),
            ["A1"] = ("42d3135f508e15da7ad7e08c41e4eaddc8bc223e50834de6d341d70c1a8374ad", "42688974fba3e13118b845bdb4d8e2ab8630e95ce6e36311b70db297eed94478"),
        };
        foreach (var paper in new[] { "A3", "A1" })
        {
            var s = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["paper"] = paper })!["id"]!;
            f.Run("sheet.titleBlock", new JsonObject { ["id"] = s, ["fields"] = new JsonObject { ["drawnBy"] = "IC", ["project"] = "Casa Popescu", ["date"] = "01.11.2026", ["revision"] = "P01" } });
            if (paper == "A3") f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = "plan:" + f.Storey, ["x"] = 120, ["y"] = 120 });
            Assert.Equal(BuiltinTitleBlocks.Standard, TitleBlocks.AssignedId(f.Model, f.Model.Get(s)!));
            Assert.Equal(expected[paper].Pens, PensHash(f, s));
            Assert.Equal(expected[paper].Dxf, CdeTransmittal.Sha256(Encoding.Latin1.GetString(Sheets.Dxf(f.Session.Reader, f.Model.Get(s)!))));
            // Named as the default explicitly, the same.
            f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = BuiltinTitleBlocks.Standard });
            Assert.Equal(expected[paper].Pens, PensHash(f, s));
        }
    }

    [Fact]
    public void Lapin_standard_duplicated_draws_the_same_fields_as_items()
    {
        var f = F();
        var s = Sheet(f);
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = s, ["fields"] = new JsonObject { ["drawnBy"] = "IC", ["project"] = "Casa Popescu", ["date"] = "01.11.2026", ["revision"] = "P01", ["status"] = "S2" } });
        var before = Texts(f, s);
        var copy = (string)f.Run("titleBlock.create", new JsonObject { ["from"] = BuiltinTitleBlocks.Standard })!["id"]!;
        Assert.Equal("Lapin standard copy", f.Model.Get(copy)!.Name);
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = copy });
        var after = Texts(f, s);
        // The same texts, the scale aside (Lapin standard prints — for none, the copy nothing).
        Assert.Equal(before.Where(t => t != "—" && t.Length > 0).OrderBy(t => t), after.Where(t => t.Length > 0).OrderBy(t => t));
        Assert.Equal(TitleBlocks.Layout(Sheets.PaperOf(f.Model.Get(s)!), null).Block, TitleBlocks.Layout(f.Model, f.Model.Get(s)!).Block);
    }

    [Fact]
    public void The_pdf_and_the_dxf_carry_the_values_the_dxf_as_a_block_with_attributes()
    {
        var f = F();
        f.Run("project.setInfo", new JsonObject { ["name"] = "Kesämökki", ["designer"] = "Arkkitehdit Oy" });
        var s = Sheet(f, "A1");
        var tb = Create(f, Template(180, 40, "bottomRight",
            new JsonObject { ["type"] = "rect", ["x"] = 0, ["y"] = 0, ["w"] = 180, ["h"] = 40, ["stroke"] = 0.5 },
            Text(3, 30, "Rakennuskohde", 1.8), Text(3, 22, "{project.name}", 4), Text(3, 10, "Suunnittelija: {project.designer}"), Text(120, 10, "{sheet.number}", 5)));
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = tb });

        var pdf = Sheets.Pdf(f.Session.Reader, [f.Model.Get(s)!]);
        var content = PdfText(pdf);
        Assert.Contains("(Kes\\344m\\366kki) Tj", content.Replace("ä", "\\344").Replace("ö", "\\366"));
        Assert.Contains("Arkkitehdit Oy", content);
        Assert.Contains("A-101", content);

        // Code page 1252 needs the code pages provider, registered here rather than by whichever test ran before.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var dxf = Encoding.GetEncoding(1252).GetString(Sheets.Dxf(f.Session.Reader, f.Model.Get(s)!));
        var lines = dxf.Split('\n').Select(x => x.Trim()).ToList();
        int Count(string kind) => lines.Where((x, i) => i > 0 && lines[i - 1] == "0" && x == kind).Count();
        Assert.Equal(1, Count("INSERT"));
        Assert.Equal(3, Count("ATTDEF"));
        Assert.Equal(3, Count("ATTRIB"));
        Assert.Equal(1, Count("SEQEND"));
        Assert.Contains("TB_Finnish", lines);
        Assert.Contains("PROJECT_NAME", lines);
        Assert.Contains("PROJECT_DESIGNER", lines);
        Assert.Contains("Kesämökki", lines);
        Assert.Contains("Suunnittelija: Arkkitehdit Oy", lines);
        Assert.Contains("Rakennuskohde", lines);   // a plain text of the block, not an attribute
        // The block table counts the block (model space, paper space and it).
        var table = dxf.IndexOf("BLOCK_RECORD\n  5\n9\n", StringComparison.Ordinal);
        Assert.Contains("AcDbSymbolTable\n 70\n3\n", dxf[table..(table + 80)]);
    }

    static string PdfText(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var sb = new StringBuilder();
        foreach (Match m in Regex.Matches(text, @"/Length (\d+) /Filter /FlateDecode[^\n]*\nstream\n"))
        {
            var at = m.Index + m.Length;
            var length = int.Parse(m.Groups[1].Value);
            try
            {
                using var z = new System.IO.Compression.ZLibStream(new MemoryStream(pdf, at, length), System.IO.Compression.CompressionMode.Decompress);
                sb.Append(new StreamReader(z, Encoding.Latin1).ReadToEnd());
            }
            catch (InvalidDataException) { }
        }
        return sb.ToString();
    }

    [Fact]
    public void The_project_information_goes_to_IFC_as_Lapin_ProjectInformation_and_comes_back()
    {
        var f = F();
        f.Run("project.setInfo", new JsonObject { ["number"] = "24/2026", ["permit"] = "AC 112/2026", ["designerAddress"] = "Huși\nVaslui" });
        f.Run("project.setParameter", new JsonObject { ["key"] = "sheetSeries", ["label"] = "Sheet series", ["value"] = "ARK" });
        f.Run("project.setParameter", new JsonObject { ["key"] = "grossArea", ["type"] = "number", ["value"] = "142,5" });
        f.Run("project.setParameter", new JsonObject { ["key"] = "handover", ["type"] = "date", ["value"] = "01.12.2026" });
        var ifc = Path.Combine(_dir, "info.ifc");
        IfcExport.Write(f.Session, ifc, null);
        var text = File.ReadAllText(ifc);
        Assert.Contains("'Lapin_ProjectInformation'", text);
        Assert.DoesNotContain("'Pset_Lapin_ProjectInformation'", text);
        Assert.Contains("IFCPROPERTYSINGLEVALUE('permit',$,IFCLABEL('AC 112/2026'),$)", text);
        Assert.Matches(@"IFCPROPERTYSINGLEVALUE\('grossArea','grossArea',IFCREAL\(142\.5\)", text);
        Assert.Contains("IFCDATE('2026-12-01')", text);
        Assert.Contains("IFCTEXT(", text);

        var b = F();
        IfcImport.Run(b.Session, ifc, null, out _);
        Assert.Equal("24/2026", ProjectInfo.Get(b.Model, "number"));
        Assert.Equal("AC 112/2026", ProjectInfo.Get(b.Model, "permit"));
        Assert.Equal("Huși\nVaslui", ProjectInfo.Get(b.Model, "designerAddress"));
        var customs = ProjectInfo.Customs(b.Model);
        Assert.Contains(customs, c => c is { Key: "sheetSeries", Label: "Sheet series", Value: "ARK", Type: "text" });
        Assert.Contains(customs, c => c is { Key: "grossArea", Type: "number", Value: "142.5" });
        Assert.Contains(customs, c => c is { Key: "handover", Type: "date", Value: "2026-12-01" });
    }

    [Fact]
    public void Project_parameters_have_unique_keys_and_values_of_their_type()
    {
        var f = F();
        f.Run("project.setParameter", new JsonObject { ["key"] = "contractor", ["label"] = "Contractor", ["group"] = "client" });
        Assert.Throws<CommandException>(() => f.Run("project.setParameter", new JsonObject { ["key"] = "client" }));        // a field's
        Assert.Throws<CommandException>(() => f.Run("project.setParameter", new JsonObject { ["key"] = "2nd" }));
        Assert.Throws<CommandException>(() => f.Run("project.setParameter", new JsonObject { ["key"] = "x", ["type"] = "number", ["value"] = "many" }));
        Assert.Throws<CommandException>(() => f.Run("project.setParameter", new JsonObject { ["key"] = "y", ["type"] = "date", ["value"] = "next week" }));
        f.Run("project.setParameter", new JsonObject { ["key"] = "contractor", ["value"] = "Constructii SRL" });
        Assert.Equal(("Contractor", "client", "Constructii SRL"), ProjectInfo.Customs(f.Model).Single() is var c ? (c.Label, c.Group, c.Value) : default);
        f.Run("project.setParameter", new JsonObject { ["key"] = "contractor", ["newKey"] = "builder" });
        Assert.Equal("builder", ProjectInfo.Customs(f.Model).Single().Key);
        f.Run("project.removeParameter", new JsonObject { ["key"] = "builder" });
        Assert.Empty(ProjectInfo.Customs(f.Model));
        var info = f.Session.Query("project.info", [])!;
        Assert.Contains((info["fields"] as JsonArray)!, x => (string?)x!["key"] == "designerRegistration" && (string?)x["group"] == "designer");
    }

    [Fact]
    public void Title_blocks_are_made_kept_assigned_and_deleted_back_to_the_default()
    {
        var f = F();
        var s = Sheet(f);
        var t = Sheet(f, name: "Sections");
        var cartus = (string)f.Run("titleBlock.create", new JsonObject { ["from"] = BuiltinTitleBlocks.Cartus, ["name"] = "Cartuș firmă" })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("titleBlock.update", new JsonObject { ["id"] = BuiltinTitleBlocks.Iso7200, ["name"] = "Mine" }));
        Assert.Throws<CommandException>(() => f.Run("titleBlock.update", new JsonObject { ["id"] = cartus, ["template"] = new JsonObject { ["w"] = 2 } }));
        Assert.Throws<CommandException>(() => f.Run("titleBlock.update", new JsonObject { ["id"] = cartus, ["template"] = Template(100, 30, "bottomRight", new JsonObject { ["type"] = "circle" }) }));
        f.Run("titleBlock.setDefault", new JsonObject { ["id"] = BuiltinTitleBlocks.Iso7200 });
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = cartus });
        Assert.Equal(cartus, TitleBlocks.AssignedId(f.Model, f.Model.Get(s)!));
        Assert.Equal(BuiltinTitleBlocks.Iso7200, TitleBlocks.AssignedId(f.Model, f.Model.Get(t)!));
        Assert.Contains("Proiect nr.", Texts(f, s));
        Assert.Contains("Identification number", Texts(f, t));
        var list = f.Session.Query("titleBlock.list", [])!;
        Assert.Equal(BuiltinTitleBlocks.Iso7200, (string?)list["default"]);
        Assert.Equal(1, (int)(list["items"] as JsonArray)!.Single(x => (string?)x!["id"] == cartus)!["uses"]!);
        // Out to a file and back in, as another computer would.
        var json = f.Session.Query("titleBlock.export", new JsonObject { ["id"] = cartus })!.AsObject();
        var again = (string)f.Run("titleBlock.import", new JsonObject { ["json"] = json.DeepClone() })!["id"]!;
        Assert.Equal("Cartuș firmă (2)", f.Model.Get(again)!.Name);
        f.Run("titleBlock.delete", new JsonObject { ["id"] = cartus });
        Assert.Equal(BuiltinTitleBlocks.Iso7200, TitleBlocks.AssignedId(f.Model, f.Model.Get(s)!));
        f.Run("titleBlock.setDefault", new JsonObject { ["id"] = again });
        f.Run("titleBlock.delete", new JsonObject { ["id"] = again });
        Assert.Equal(BuiltinTitleBlocks.Standard, TitleBlocks.AssignedId(f.Model, f.Model.Get(s)!));
        Assert.Null(TitleBlocks.TemplateOf(f.Model, f.Model.Get(t)!));
    }

    [Fact]
    public void A_logo_travels_inside_an_exported_title_block()
    {
        var f = F();
        // A 1 × 1 PNG.
        const string png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";
        var image = (string)f.Run("image.add", new JsonObject { ["name"] = "Logo", ["mime"] = "image/png", ["data"] = png })!["id"]!;
        var tb = Create(f, Template(100, 30, "bottomRight", new JsonObject { ["type"] = "image", ["x"] = 2, ["y"] = 2, ["w"] = 26, ["h"] = 26, ["imageId"] = image }));
        var s = Sheet(f);
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = tb });
        var img = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!).Pens.SelectMany(p => p.Images).Single();
        Assert.Equal(image, img.ImageId);
        Assert.Equal((420.0 - 10 - 100 + 2, 297.0 - 10 - 28), (img.Corners[0].X, img.Corners[0].Y));
        var json = f.Session.Query("titleBlock.export", new JsonObject { ["id"] = tb })!.AsObject();
        Assert.Equal(png, (string?)json["template"]!["items"]![0]!["data"]);
        var g = F();
        var back = (string)g.Run("titleBlock.import", new JsonObject { ["json"] = json.DeepClone() })!["id"]!;
        var item = TitleBlocks.TemplateById(g.Model, back)!.Items[0]!;
        Assert.Equal(png, g.Model.Get((string)item["imageId"]!)!.Str("data"));
    }

    [Fact]
    public void A_revision_table_item_lists_the_issues_in_its_box()
    {
        var f = F();
        var s = Sheet(f);
        var tb = Create(f, Template(120, 40, "bottomRight",
            new JsonObject { ["type"] = "revisions", ["x"] = 0, ["y"] = 20, ["w"] = 120, ["h"] = 20, ["rowH"] = 5, ["labels"] = new JsonObject { ["revision"] = "MUUTOS" } }));
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = tb });
        var page = Sheets.Compose(f.Session.Reader, f.Model.Get(s)!, issuing: new Sheets.Issuing("P01", "S2", "For coordination", "2026-11-06T10:00:00Z"));
        var texts = page.Pens.SelectMany(p => p.Texts).Select(t => t.Text).ToList();
        Assert.Contains("MUUTOS", texts);
        Assert.Contains("P01", texts);
        Assert.Contains("06.11.2026", texts);
        Assert.Contains("For coordination", texts);
        // No table above the block: the template has its own.
        Assert.DoesNotContain("REV", texts);
    }
    [Fact]
    public void A_blank_sheet_draws_no_frame_no_title_block_and_prints_what_is_drawn_on_its_paper()
    {
        // Forum topic 346, decision 993: None (blank sheet), kept on the sheet so it differs from inheriting the project's default.
        var f = F();
        f.Wall(0, 0, 8, 0);
        var s = Sheet(f);
        var inherits = Sheet(f, name: "Sections");
        f.Run("titleBlock.setDefault", new JsonObject { ["id"] = BuiltinTitleBlocks.Cartus });
        f.Run("sheet.titleBlock", new JsonObject { ["id"] = s, ["fields"] = new JsonObject { ["revision"] = "P01" } });
        f.Run("sheet.addViewport", new JsonObject { ["id"] = s, ["viewId"] = "plan:" + f.Storey, ["x"] = 380, ["y"] = 260 });
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = s, ["titleBlockId"] = BuiltinTitleBlocks.None });
        var sheet = f.Model.Get(s)!;
        Assert.Equal(BuiltinTitleBlocks.None, sheet.Str(TitleBlocks.SheetKey));
        Assert.Equal(BuiltinTitleBlocks.None, TitleBlocks.AssignedId(f.Model, sheet));
        Assert.Equal("None (blank sheet)", TitleBlocks.NameOf(f.Model, BuiltinTitleBlocks.None));
        Assert.Equal(BuiltinTitleBlocks.Cartus, TitleBlocks.AssignedId(f.Model, f.Model.Get(inherits)!));
        // No frame, no block, no revision table: only the view and its title.
        var pens = Sheets.Compose(f.Session.Reader, sheet).Pens;
        Assert.DoesNotContain(pens, p => p.Layer == "FRAME" || p.Block != null);
        Assert.DoesNotContain(pens.SelectMany(p => p.Texts), t => t.Text is "P01" or "Proiect nr." or "REV");
        Assert.Contains(pens, p => p.Viewport != null);
        // A view in the corner where a block would sit is fine: there is none to sit over.
        var placed = Sheets.Place(f.Session.Reader, sheet).Single();
        Assert.DoesNotContain("titleBlock", Sheets.Problems(f.Model, sheet, placed));
        Assert.Contains("titleBlock", Sheets.Problems(sheet, placed));
        // The user's own frame drawn on the paper prints, in the PDF too.
        f.Run("drafting.draw", new JsonObject { ["viewId"] = PaperViews.IdOf(s), ["shape"] = new JsonObject
        {
            ["type"] = "polyline", ["closed"] = true,
            ["pts"] = new JsonArray(new JsonArray(0.005, 0.005), new JsonArray(0.415, 0.005), new JsonArray(0.415, 0.292), new JsonArray(0.005, 0.292)),
        } });
        Assert.Contains(Sheets.Compose(f.Session.Reader, f.Model.Get(s)!).Pens.SelectMany(p => p.Segments), sg => Math.Abs(sg.A.X - 5) < 1e-6 && Math.Abs(sg.A.Y - 292) < 1e-6);
        Assert.NotEmpty(Sheets.Pdf(f.Session.Reader, [f.Model.Get(s)!]));
        // One undo step brings the inherited default back; nothing to duplicate; a new sheet may start blank.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(f.Model.Get(s)!.Str(TitleBlocks.SheetKey));
        Assert.Equal(BuiltinTitleBlocks.Cartus, TitleBlocks.AssignedId(f.Model, f.Model.Get(s)!));
        Assert.Throws<CommandException>(() => f.Run("titleBlock.create", new JsonObject { ["from"] = BuiltinTitleBlocks.None }));
        Assert.DoesNotContain((f.Session.Query("titleBlock.list", [])!["items"] as JsonArray)!, x => (string?)x!["id"] == BuiltinTitleBlocks.None);
        var blank = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Sketch", ["paper"] = "A3", ["titleBlockId"] = BuiltinTitleBlocks.None })!["id"]!;
        Assert.DoesNotContain(Sheets.Compose(f.Session.Reader, f.Model.Get(blank)!).Pens, p => p.Layer == "FRAME");
        Assert.Throws<CommandException>(() => f.Run("sheet.create", new JsonObject { ["name"] = "X", ["titleBlockId"] = "nothing" }));
    }

    /// <summary>
    /// Forum topic 209: a font chosen in the Standard text style (for the letters it has) printed the annotations in it, the title
    /// block in Lapin Sans. The built-in title block, its revision table, the views' titles and a template's texts with no style of
    /// their own take the Standard text style's font; a text that names a font or a style keeps it.
    /// </summary>
    [Fact]
    public void Title_blocks_print_in_the_standard_text_styles_font()
    {
        var f = F();
        var a = Sheet(f, name: "Rzut parteru");
        f.Run("sheet.addViewport", new JsonObject { ["id"] = a, ["viewId"] = "plan:" + f.Storey, ["x"] = 150, ["y"] = 120 });
        List<PenText> All() => [.. Sheets.Compose(f.Session.Reader, f.Model.Get(a)!).Pens.SelectMany(p => p.Texts)];
        Assert.All(All(), t => Assert.Equal("sans", t.Font));
        f.Run("standards.set", new JsonObject { ["kind"] = "text", ["entry"] = new JsonObject { ["id"] = "standard", ["name"] = "Standard", ["height"] = 2.5, ["font"] = "serif" } });
        var built = All();
        Assert.Contains(built, t => t.Text == "PROJECT" && t.Font == "serif");
        Assert.Contains(built, t => t.Text == "Rzut parteru" && t.Font == "serif");
        Assert.DoesNotContain(built, t => t.Font == "sans");

        var tb = Create(f, Template(120, 40, "bottomRight", Text(2, 30, "{sheet.name}"),
            new JsonObject { ["type"] = "text", ["at"] = new JsonArray(2, 20), ["text"] = "Mono", ["h"] = 2.5, ["font"] = "mono" }));
        f.Run("sheet.setTitleBlock", new JsonObject { ["id"] = a, ["titleBlockId"] = tb });
        var own = All();
        Assert.Contains(own, t => t.Text == "Rzut parteru" && t.Font == "serif");
        Assert.Contains(own, t => t.Text == "Mono" && t.Font == "mono");
    }
}
