using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace PigFarmAI.Web.Services.Excel;

// =====================================================================
// Phần logic thuần (không phụ thuộc EF Core) cho chức năng Nhập Excel
// Sheet 2: "2_KhoiTaoLoNuoi" – Khởi tạo lô nuôi và nhập heo giống.
// Được dùng chung bởi web app và project kiểm thử PigFarmAI.Checks.
// =====================================================================

public static class LoNuoiExcelTemplate
{
    public const string DataSheetName = "2_KhoiTaoLoNuoi";
    public const string GuideSheetName = "HuongDan";
    public const string BarnSheetName = "DanhMucChuong";
    public const string NewBarnSheetName = "ChuongMoi";
    public static readonly string[] NewBarnHeaders = ["MaChuong", "TenChuong", "SucChua"];

    public const int MaxDataRows = 500;
    public const int MaxOpeningPigs = 500;
    public const int MaxMaLoLength = 47;          // "ML-" + MaLo <= 50 ký tự (giới hạn cột MaPhieu)
    public const string MaPhieuPrefix = "ML-";
    public const decimal MinAvgKg = 3m;           // Ngưỡng cảnh báo trọng lượng giống bình quân
    public const decimal MaxAvgKg = 60m;

    public static readonly string[] Headers =
        ["MaLo", "MaChuong", "NgayNhapDan", "SoLuongHeo", "TongKgGiong", "NguonGiong", "GhiChu"];

    public static readonly string[] RequiredHeaders =
        ["MaLo", "NgayNhapDan", "SoLuongHeo", "TongKgGiong"];

    public static string BuildMaPhieu(string maLo) => MaPhieuPrefix + maLo;
}

public readonly record struct XlsxCell(string Value, bool IsNumber)
{
    public static readonly XlsxCell Empty = new("", false);
    public bool IsEmpty => string.IsNullOrWhiteSpace(Value);
}

public sealed record XlsxRow(int RowNumber, IReadOnlyDictionary<int, XlsxCell> Cells)
{
    public XlsxCell this[int column] => Cells.TryGetValue(column, out var c) ? c : XlsxCell.Empty;
    public bool IsBlank => Cells.Values.All(c => c.IsEmpty);
}

/// <summary>
/// Bộ đọc .xlsx tối giản (OpenXML SpreadsheetML) – an toàn trước file độc hại:
/// chặn DTD, giới hạn dung lượng giải nén từng phần, giới hạn số dòng.
/// </summary>
public static class SimpleXlsxReader
{
    public const long MaxPartBytes = 20L * 1024 * 1024;

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";

    public static (string SheetName, List<XlsxRow> Rows) ReadSheet(Stream xlsx, string preferredSheetName, int maxRows,
        bool optional = false)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(xlsx, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("Tệp không đúng định dạng Excel .xlsx (có thể là .xls cũ hoặc tệp bị hỏng). Vui lòng lưu lại dưới dạng .xlsx.");
        }

        using (zip)
        {
            var workbook = LoadPart(zip, "xl/workbook.xml")
                ?? throw new InvalidDataException("Tệp Excel không có workbook hợp lệ.");
            var rels = LoadPart(zip, "xl/_rels/workbook.xml.rels")
                ?? throw new InvalidDataException("Tệp Excel thiếu thông tin liên kết sheet.");

            var sheets = workbook.Root!.Element(Main + "sheets")?.Elements(Main + "sheet")
                .Select(s => new { Name = (string?)s.Attribute("name") ?? "", RelId = (string?)s.Attribute(RelNs + "id") ?? "" })
                .ToList() ?? [];
            if (sheets.Count == 0) throw new InvalidDataException("Tệp Excel không có sheet nào.");

            var chosen = sheets.FirstOrDefault(s => string.Equals(s.Name.Trim(), preferredSheetName, StringComparison.OrdinalIgnoreCase));
            if (chosen == null && optional) return ("", []);
            chosen ??= sheets[0];

            var target = rels.Root!.Elements(PkgRel + "Relationship")
                .FirstOrDefault(r => (string?)r.Attribute("Id") == chosen.RelId)?.Attribute("Target")?.Value
                ?? throw new InvalidDataException($"Không tìm thấy dữ liệu của sheet '{chosen.Name}'.");

            var sheetPath = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
            var sheetDoc = LoadPart(zip, sheetPath)
                ?? throw new InvalidDataException($"Không đọc được sheet '{chosen.Name}'.");

            var sharedStrings = LoadSharedStrings(zip);
            var rows = new List<XlsxRow>();

            var sheetData = sheetDoc.Root!.Element(Main + "sheetData");
            if (sheetData == null) return (chosen.Name, rows);

            int sequentialRow = 0;
            foreach (var rowEl in sheetData.Elements(Main + "row"))
            {
                int rowNumber = int.TryParse((string?)rowEl.Attribute("r"), out var rn) ? rn : sequentialRow + 1;
                sequentialRow = rowNumber;

                var cells = new Dictionary<int, XlsxCell>();
                int sequentialCol = -1;
                foreach (var c in rowEl.Elements(Main + "c"))
                {
                    var cellRef = (string?)c.Attribute("r");
                    int col = cellRef != null ? ColumnIndex(cellRef) : sequentialCol + 1;
                    sequentialCol = col;
                    if (col < 0 || col > 50) continue;

                    var type = (string?)c.Attribute("t");
                    string value;
                    bool isNumber = false;
                    switch (type)
                    {
                        case "s":
                            value = int.TryParse(c.Element(Main + "v")?.Value, out var idx) && idx >= 0 && idx < sharedStrings.Count
                                ? sharedStrings[idx] : "";
                            break;
                        case "inlineStr":
                            value = ConcatText(c.Element(Main + "is"));
                            break;
                        case "b":
                            value = c.Element(Main + "v")?.Value == "1" ? "TRUE" : "FALSE";
                            break;
                        case "str":
                        case "e":
                            value = c.Element(Main + "v")?.Value ?? "";
                            break;
                        default:
                            value = c.Element(Main + "v")?.Value ?? "";
                            isNumber = value.Length > 0;
                            break;
                    }
                    cells[col] = new XlsxCell(value.Trim(), isNumber);
                }

                var row = new XlsxRow(rowNumber, cells);
                if (row.IsBlank) continue;
                rows.Add(row);
                if (rows.Count > maxRows + 1)
                    throw new InvalidDataException($"Tệp vượt quá giới hạn {maxRows} dòng dữ liệu cho mỗi lần nhập. Vui lòng chia nhỏ tệp.");
            }

            return (chosen.Name, rows);
        }
    }

    public static int ColumnIndex(string cellRef)
    {
        int col = 0, i = 0;
        while (i < cellRef.Length && char.IsLetter(cellRef[i]))
        {
            col = col * 26 + (char.ToUpperInvariant(cellRef[i]) - 'A' + 1);
            i++;
        }
        return col - 1;
    }

    private static List<string> LoadSharedStrings(ZipArchive zip)
    {
        var doc = LoadPart(zip, "xl/sharedStrings.xml");
        if (doc == null) return [];
        return doc.Root!.Elements(Main + "si").Select(ConcatText).ToList();
    }

    // Nối toàn bộ <t> (kể cả rich text <r><t>), bỏ qua phiên âm <rPh>.
    private static string ConcatText(XElement? el)
    {
        if (el == null) return "";
        var sb = new StringBuilder();
        foreach (var t in el.Descendants(Main + "t"))
        {
            if (t.Ancestors(Main + "rPh").Any()) continue;
            sb.Append(t.Value);
        }
        return sb.ToString();
    }

    private static XDocument? LoadPart(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path) ?? zip.Entries.FirstOrDefault(e => string.Equals(e.FullName, path, StringComparison.OrdinalIgnoreCase));
        if (entry == null) return null;
        if (entry.Length > MaxPartBytes)
            throw new InvalidDataException("Tệp Excel quá lớn sau khi giải nén. Vui lòng giảm số dòng dữ liệu.");

        using var source = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + read > MaxPartBytes)
                throw new InvalidDataException("Tệp Excel quá lớn sau khi giải nén. Vui lòng giảm số dòng dữ liệu.");
            buffer.Write(chunk, 0, read);
        }
        buffer.Position = 0;

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true
        };
        using var reader = XmlReader.Create(buffer, settings);
        return XDocument.Load(reader);
    }
}

/// <summary>Bộ ghi .xlsx tối giản dùng để sinh tệp mẫu (template).</summary>
public static class SimpleXlsxWriter
{
    public sealed record SheetSpec(
        string Name,
        IReadOnlyList<IReadOnlyList<object?>> Rows,
        double[] ColumnWidths,
        int[]? TextColumns = null,
        bool StyledHeader = true);

    public static byte[] Build(IReadOnlyList<SheetSpec> sheets)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var ct = new StringBuilder();
            ct.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            ct.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
            ct.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
            ct.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
            ct.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
            ct.Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
            for (int i = 1; i <= sheets.Count; i++)
                ct.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            ct.Append("</Types>");
            Write(zip, "[Content_Types].xml", ct.ToString());

            Write(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");

            var wb = new StringBuilder();
            wb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            wb.Append("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
            for (int i = 0; i < sheets.Count; i++)
                wb.Append($"<sheet name=\"{Esc(sheets[i].Name)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>");
            wb.Append("</sheets></workbook>");
            Write(zip, "xl/workbook.xml", wb.ToString());

            var wbRels = new StringBuilder();
            wbRels.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            wbRels.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            for (int i = 1; i <= sheets.Count; i++)
                wbRels.Append($"<Relationship Id=\"rId{i}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>");
            wbRels.Append($"<Relationship Id=\"rId{sheets.Count + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
            wbRels.Append("</Relationships>");
            Write(zip, "xl/_rels/workbook.xml.rels", wbRels.ToString());

            Write(zip, "xl/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF065F46\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"3\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
                "<xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/></cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                "</styleSheet>");

            for (int i = 0; i < sheets.Count; i++)
                Write(zip, $"xl/worksheets/sheet{i + 1}.xml", BuildSheet(sheets[i]));
        }
        return ms.ToArray();
    }

    private static string BuildSheet(SheetSpec sheet)
    {
        var textCols = new HashSet<int>(sheet.TextColumns ?? []);
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
        if (sheet.StyledHeader)
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
        if (sheet.ColumnWidths.Length > 0)
        {
            sb.Append("<cols>");
            for (int c = 0; c < sheet.ColumnWidths.Length; c++)
            {
                var style = textCols.Contains(c) ? " style=\"2\"" : "";
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{sheet.ColumnWidths[c].ToString(CultureInfo.InvariantCulture)}\" customWidth=\"1\"{style}/>");
            }
            sb.Append("</cols>");
        }
        sb.Append("<sheetData>");
        for (int r = 0; r < sheet.Rows.Count; r++)
        {
            sb.Append($"<row r=\"{r + 1}\">");
            var row = sheet.Rows[r];
            for (int c = 0; c < row.Count; c++)
            {
                var value = row[c];
                if (value == null) continue;
                var cellRef = ColumnName(c) + (r + 1);
                var style = (r == 0 && sheet.StyledHeader) ? " s=\"1\"" : (textCols.Contains(c) ? " s=\"2\"" : "");
                switch (value)
                {
                    case int or long or decimal or double or float:
                        sb.Append($"<c r=\"{cellRef}\"{style}><v>{Convert.ToString(value, CultureInfo.InvariantCulture)}</v></c>");
                        break;
                    default:
                        sb.Append($"<c r=\"{cellRef}\" t=\"inlineStr\"{style}><is><t xml:space=\"preserve\">{Esc(value.ToString() ?? "")}</t></is></c>");
                        break;
                }
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData></worksheet>");
        return sb.ToString();
    }

    public static string ColumnName(int index)
    {
        var name = "";
        index++;
        while (index > 0)
        {
            int rem = (index - 1) % 26;
            name = (char)('A' + rem) + name;
            index = (index - 1) / 26;
        }
        return name;
    }

    private static string Esc(string s)
    {
        var cleaned = new string(s.Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || ch >= ' ').ToArray());
        return SecurityElement.Escape(cleaned) ?? "";
    }

    private static void Write(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }
}

public enum LoNuoiImportStatus
{
    HopLe,      // Sẽ được tạo mới
    DaTonTai,   // Mã lô đã có trong hệ thống -> bỏ qua (chống nhập trùng lần 2)
    Loi         // Vi phạm quy tắc -> không nhập
}

public sealed class LoNuoiImportRow
{
    public int RowNumber { get; set; }
    public string MaLo { get; set; } = "";
    public string MaChuong { get; set; } = "";
    public DateTime? NgayNhapDan { get; set; }
    public int? SoLuongHeo { get; set; }
    public decimal? TongKgGiong { get; set; }
    public string? NguonGiong { get; set; }
    public string? GhiChu { get; set; }

    public string RawNgayNhapDan { get; set; } = "";
    public string RawSoLuongHeo { get; set; } = "";
    public string RawTongKgGiong { get; set; } = "";

    // Kết quả đối chiếu với hệ thống
    public List<long> ChuongIds { get; } = [];
    public List<ChuongLookup> NewBarns { get; } = [];
    public string[] BarnCodes => MaChuong.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    public string? TenChuong { get; set; }
    public int? SucChua { get; set; }

    public LoNuoiImportStatus Status { get; set; } = LoNuoiImportStatus.HopLe;
    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];

    public string MaPhieu => LoNuoiExcelTemplate.BuildMaPhieu(MaLo);

    public decimal? TrongLuongBinhQuan =>
        SoLuongHeo is > 0 && TongKgGiong is > 0 ? Math.Round(TongKgGiong.Value / SoLuongHeo.Value, 2) : null;

    public double? TyLeLapDay =>
        SucChua is > 0 && SoLuongHeo.HasValue ? Math.Round(100.0 * SoLuongHeo.Value / SucChua.Value, 1) : null;

    /// <summary>Bản sao dữ liệu gốc (bỏ kết quả kiểm tra) để kiểm tra lại ngay trước khi ghi DB.</summary>
    public LoNuoiImportRow CloneForRevalidation() => new()
    {
        RowNumber = RowNumber,
        MaLo = MaLo,
        MaChuong = MaChuong,
        NgayNhapDan = NgayNhapDan,
        SoLuongHeo = SoLuongHeo,
        TongKgGiong = TongKgGiong,
        NguonGiong = NguonGiong,
        GhiChu = GhiChu,
        RawNgayNhapDan = RawNgayNhapDan,
        RawSoLuongHeo = RawSoLuongHeo,
        RawTongKgGiong = RawTongKgGiong
    };
}

public sealed record ChuongLookup(
    long ChuongId,
    string MaChuong,
    string TenChuong,
    int SucChua,
    bool DangHoatDong,
    string? MaLoDangNuoi);

public static class LoNuoiExcelParser
{
    public static Dictionary<string, ChuongLookup> ParseNewBarns(
        IReadOnlyList<XlsxRow> rows, List<string> errors)
    {
        var barns = new Dictionary<string, ChuongLookup>(StringComparer.OrdinalIgnoreCase);
        var nonBlank = rows.Where(r => !r.IsBlank).ToList();
        if (nonBlank.Count == 0) return barns;

        var columns = LoNuoiExcelTemplate.NewBarnHeaders.Select(header =>
            nonBlank[0].Cells.Where(c => string.Equals(c.Value.Value.Trim(), header, StringComparison.OrdinalIgnoreCase))
                .Select(c => c.Key).DefaultIfEmpty(-1).First()).ToArray();
        if (columns.Contains(-1))
        {
            errors.Add("Sheet ChuongMoi cần các cột MaChuong, TenChuong và SucChua.");
            return barns;
        }

        foreach (var row in nonBlank.Skip(1))
        {
            var code = row[columns[0]].Value.Trim().ToUpperInvariant();
            var name = row[columns[1]].Value.Trim();
            if (code.Length is 0 or > 50 || code.Contains(',') || name.Length is 0 or > 150 ||
                !int.TryParse(row[columns[2]].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var capacity) ||
                capacity <= 0)
            {
                errors.Add($"Sheet ChuongMoi, dòng {row.RowNumber}: cần mã chuồng tối đa 50 ký tự, tên tối đa 150 ký tự và sức chứa nguyên dương.");
                continue;
            }

            if (!barns.TryAdd(code, new ChuongLookup(0, code, name, capacity, true, null)))
                errors.Add($"Sheet ChuongMoi, dòng {row.RowNumber}: mã chuồng {code} bị lặp.");
        }
        return barns;
    }

    private static readonly string[] DateFormats =
    [
        "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy",
        "yyyy-MM-dd", "yyyy/MM/dd",
        "dd/MM/yyyy HH:mm", "d/M/yyyy H:mm", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm:ss"
    ];

    private static readonly Regex ThousandsPattern = new(@"^\d{1,3}([.,]\d{3})+$", RegexOptions.Compiled);

    /// <summary>Chuyển các dòng Excel thành dữ liệu lô nuôi. Trả về lỗi cấp tệp nếu thiếu cột bắt buộc.</summary>
    public static (List<LoNuoiImportRow> Rows, List<string> FileErrors) Parse(IReadOnlyList<XlsxRow> sheetRows)
    {
        var fileErrors = new List<string>();
        var result = new List<LoNuoiImportRow>();

        if (sheetRows.Count == 0)
        {
            fileErrors.Add("Sheet không có dữ liệu. Vui lòng điền thông tin lô nuôi bắt đầu từ dòng 2.");
            return (result, fileErrors);
        }

        var header = sheetRows[0];
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (col, cell) in header.Cells)
        {
            var key = NormalizeHeader(cell.Value);
            if (key.Length > 0 && !map.ContainsKey(key)) map[key] = col;
        }

        foreach (var required in LoNuoiExcelTemplate.RequiredHeaders)
        {
            if (!map.ContainsKey(NormalizeHeader(required)))
                fileErrors.Add($"Thiếu cột bắt buộc '{required}' ở dòng tiêu đề (dòng {header.RowNumber}). Vui lòng dùng đúng tệp mẫu.");
        }
        if (fileErrors.Count > 0) return (result, fileErrors);

        int Col(string name) => map.TryGetValue(NormalizeHeader(name), out var c) ? c : -1;
        XlsxCell Get(XlsxRow r, string name) { var c = Col(name); return c < 0 ? XlsxCell.Empty : r[c]; }

        var dataRows = sheetRows.Skip(1).ToList();
        if (dataRows.Count == 0)
            fileErrors.Add("Chưa có dòng dữ liệu nào bên dưới dòng tiêu đề.");
        if (dataRows.Count > LoNuoiExcelTemplate.MaxDataRows)
            fileErrors.Add($"Mỗi lần chỉ được nhập tối đa {LoNuoiExcelTemplate.MaxDataRows} lô.");
        if (fileErrors.Count > 0) return (result, fileErrors);

        foreach (var r in dataRows)
        {
            var row = new LoNuoiImportRow
            {
                RowNumber = r.RowNumber,
                MaLo = Get(r, "MaLo").Value.Trim().ToUpperInvariant(),
                MaChuong = Get(r, "MaChuong").Value.Trim().ToUpperInvariant(),
                NguonGiong = NullIfEmpty(Get(r, "NguonGiong").Value),
                GhiChu = NullIfEmpty(Get(r, "GhiChu").Value)
            };

            var ngay = Get(r, "NgayNhapDan");
            var soLuong = Get(r, "SoLuongHeo");
            var tongKg = Get(r, "TongKgGiong");
            row.RawNgayNhapDan = ngay.Value;
            row.RawSoLuongHeo = soLuong.Value;
            row.RawTongKgGiong = tongKg.Value;

            row.NgayNhapDan = ParseDate(ngay);
            row.SoLuongHeo = ParseInt(soLuong);
            row.TongKgGiong = ParseDecimal(tongKg);

            result.Add(row);
        }

        return (result, fileErrors);
    }

    public static string NormalizeHeader(string header)
    {
        // Chấp nhận "Ma Lo", "ma_lo", "MaLo (*)"...
        var cut = header.Split('(')[0];
        var sb = new StringBuilder();
        foreach (var ch in cut.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch == 'đ' || ch == 'Đ' ? 'd' : ch));
        }
        return sb.ToString();
    }

    public static DateTime? ParseDate(XlsxCell cell)
    {
        if (cell.IsEmpty) return null;
        var text = cell.Value.Trim();

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial)
            && (cell.IsNumber || !text.Contains('/')) && serial > 1 && serial < 2958465)
        {
            try { return DateTime.FromOADate(serial).Date; } catch (ArgumentException) { return null; }
        }

        if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var d))
            return d.Date;
        return null;
    }

    public static int? ParseInt(XlsxCell cell)
    {
        if (cell.IsEmpty) return null;
        var text = cell.Value.Replace(" ", "");
        if (!cell.IsNumber && ThousandsPattern.IsMatch(text))
            text = text.Replace(".", "").Replace(",", "");
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) && d == Math.Truncate(d)
            && d >= int.MinValue && d <= int.MaxValue)
            return (int)d;
        return null;
    }

    public static decimal? ParseDecimal(XlsxCell cell)
    {
        if (cell.IsEmpty) return null;
        var text = cell.Value.Replace(" ", "");
        if (cell.IsNumber)
            return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;

        int lastDot = text.LastIndexOf('.'), lastComma = text.LastIndexOf(',');
        if (lastDot >= 0 && lastComma >= 0)
        {
            // Dấu xuất hiện sau cùng là dấu thập phân: "2.090,5" hoặc "2,090.5"
            text = lastComma > lastDot ? text.Replace(".", "").Replace(',', '.') : text.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            text = text.Replace(',', '.'); // Kiểu Việt Nam: "2090,5"
        }
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

public static class LoNuoiImportValidator
{
    /// <summary>
    /// Kiểm tra toàn bộ dòng theo quy tắc nghiệp vụ PigFarmAI (không truy cập DB – dữ liệu tra cứu truyền vào).
    /// </summary>
    public static void Validate(
        IReadOnlyList<LoNuoiImportRow> rows,
        IReadOnlyDictionary<string, ChuongLookup> chuongs,
        ISet<string> existingMaLo,
        ISet<string> existingMaPhieu,
        DateTime now, long remainingFarmCapacity = long.MaxValue)
    {
        var seenMaLo = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var seenChuong = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            row.Errors.Clear();
            row.Warnings.Clear();
            row.Status = LoNuoiImportStatus.HopLe;

            // 1. Mã lô
            if (string.IsNullOrWhiteSpace(row.MaLo))
                row.Errors.Add("Thiếu Mã lô (MaLo).");
            else if (row.MaLo.Length > LoNuoiExcelTemplate.MaxMaLoLength)
                row.Errors.Add($"Mã lô tối đa {LoNuoiExcelTemplate.MaxMaLoLength} ký tự.");
            else if (!Regex.IsMatch(row.MaLo, @"^[A-Z0-9][A-Z0-9_\-./]*$"))
                row.Errors.Add("Mã lô chỉ gồm chữ không dấu, số và các ký tự - _ . /");
            else if (seenMaLo.TryGetValue(row.MaLo, out var firstRow))
                row.Errors.Add($"Mã lô bị lặp trong tệp (trùng với dòng {firstRow}).");
            else
                seenMaLo[row.MaLo] = row.RowNumber;

            // 2. Chuồng nuôi
            var barns = new List<ChuongLookup>();
            var codes = chuongs.ContainsKey(row.MaChuong) ? new[] { row.MaChuong } : row.BarnCodes;
            row.ChuongIds.Clear();
            row.NewBarns.Clear();
            row.TenChuong = null;
            row.SucChua = null;
            var undeclaredCodes = new List<string>();
            foreach (var code in codes.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!chuongs.TryGetValue(code, out var barn))
                {
                    if (code.Length > 50 || code.Any(char.IsControl))
                        row.Errors.Add($"Mã chuồng '{code}' phải có tối đa 50 ký tự và không chứa ký tự điều khiển.");
                    else
                        undeclaredCodes.Add(code);
                    continue;
                }
                barns.Add(barn);
                if (!barn.DangHoatDong)
                    row.Errors.Add($"Chuồng {barn.MaChuong} đang ngưng hoạt động.");
            }
            if (undeclaredCodes.Count > 0 && row.SoLuongHeo is > 0 and <= LoNuoiExcelTemplate.MaxOpeningPigs)
            {
                var knownCapacity = barns.Sum(c => (long)c.SucChua);
                var missingCapacity = Math.Max(row.SoLuongHeo.Value - knownCapacity, undeclaredCodes.Count);
                var perBarn = missingCapacity / undeclaredCodes.Count;
                var remainder = missingCapacity % undeclaredCodes.Count;
                for (var i = 0; i < undeclaredCodes.Count; i++)
                {
                    var code = undeclaredCodes[i];
                    var capacity = (int)(perBarn + (i < remainder ? 1 : 0));
                    barns.Add(new ChuongLookup(0, code, code, capacity, true, null));
                }
                row.Warnings.Add("Chuồng mới chưa khai báo sức chứa sẽ dùng số heo của lô để tính sức chứa ban đầu.");
            }
            foreach (var barn in barns)
            {
                if (barn.ChuongId == 0) row.NewBarns.Add(barn);
                else row.ChuongIds.Add(barn.ChuongId);
            }
            if (barns.Count > 0)
            {
                row.TenChuong = string.Join(", ", barns.Select(c => c.TenChuong));
                var capacity = barns.Sum(c => (long)c.SucChua);
                row.SucChua = (int)Math.Min(capacity, int.MaxValue);
            }

            // 3. Ngày nhập đàn
            if (!row.NgayNhapDan.HasValue)
                row.Errors.Add(string.IsNullOrWhiteSpace(row.RawNgayNhapDan)
                    ? "Thiếu Ngày nhập đàn."
                    : $"Ngày nhập đàn '{row.RawNgayNhapDan}' không hợp lệ (định dạng dd/MM/yyyy).");
            else if (row.NgayNhapDan.Value.Date > now.Date)
                row.Errors.Add("Ngày nhập đàn không được ở tương lai.");
            else if (row.NgayNhapDan.Value.Date < now.Date.AddDays(-365))
                row.Warnings.Add("Ngày nhập đàn đã hơn 1 năm – vui lòng kiểm tra lại.");

            // 4. Số lượng heo
            if (!row.SoLuongHeo.HasValue)
                row.Errors.Add(string.IsNullOrWhiteSpace(row.RawSoLuongHeo)
                    ? "Thiếu Số lượng heo."
                    : $"Số lượng heo '{row.RawSoLuongHeo}' phải là số nguyên.");
            else if (row.SoLuongHeo <= 0)
                row.Errors.Add("Số lượng heo phải lớn hơn 0.");
            else if (row.SoLuongHeo > LoNuoiExcelTemplate.MaxOpeningPigs)
                row.Errors.Add($"Mỗi lô chỉ được mở đàn tối đa {LoNuoiExcelTemplate.MaxOpeningPigs} con khi nhập Excel.");
            else if (row.SucChua.HasValue && row.SoLuongHeo > row.SucChua)
                row.Errors.Add($"Số lượng ({row.SoLuongHeo} con) vượt sức chứa của lô ({row.SucChua} con).");

            // 5. Tổng khối lượng giống
            if (!row.TongKgGiong.HasValue)
                row.Errors.Add(string.IsNullOrWhiteSpace(row.RawTongKgGiong)
                    ? "Thiếu Tổng kg giống."
                    : $"Tổng kg giống '{row.RawTongKgGiong}' không phải số hợp lệ.");
            else if (row.TongKgGiong < 0.1m)
                row.Errors.Add("Tổng kg giống phải từ 0,1 kg trở lên.");
            else if (row.TongKgGiong > 1_000_000m)
                row.Errors.Add("Tổng kg giống vượt giới hạn cho phép.");
            else if (decimal.Round(row.TongKgGiong.Value, 3) != row.TongKgGiong.Value)
                row.Errors.Add("Tổng kg giống chỉ được có tối đa 3 chữ số thập phân.");
            else if (row.TrongLuongBinhQuan is { } avg && (avg < LoNuoiExcelTemplate.MinAvgKg || avg > LoNuoiExcelTemplate.MaxAvgKg))
                row.Warnings.Add($"Trọng lượng bình quân {avg:N2} kg/con bất thường (thường {LoNuoiExcelTemplate.MinAvgKg:0}–{LoNuoiExcelTemplate.MaxAvgKg:0} kg). Kiểm tra lại đơn vị kg.");

            // 6. Độ dài trường tự do
            if (row.NguonGiong?.Length > 200) row.Errors.Add("Nguồn giống tối đa 200 ký tự.");
            if (row.GhiChu?.Length > 900) row.Errors.Add("Ghi chú tối đa 900 ký tự.");

            // 7. Quy tắc BR-01: mỗi chuồng chỉ có 1 lô đang hoạt động
            bool maLoExists = !string.IsNullOrWhiteSpace(row.MaLo) && existingMaLo.Contains(row.MaLo);
            if (!maLoExists)
            {
                foreach (var barn in barns)
                {
                    if (!string.IsNullOrEmpty(barn.MaLoDangNuoi))
                        row.Errors.Add($"Chuồng {barn.MaChuong} đang có lô {barn.MaLoDangNuoi} hoạt động. Cần kết thúc lô đó trước.");
                    else if (seenChuong.TryGetValue(barn.MaChuong, out var barnRow))
                        row.Errors.Add($"Chuồng {barn.MaChuong} đã được dùng cho lô khác ở dòng {barnRow} trong tệp.");
                }
            }

            // 8. Chống nhập trùng lần 2 (idempotent)
            if (maLoExists)
            {
                row.Errors.Clear();
                row.Status = LoNuoiImportStatus.DaTonTai;
                row.Warnings.Add($"Lô {row.MaLo} đã có trong hệ thống – giữ nguyên số liệu đang nuôi, không tạo trùng.");
                continue;
            }
            if (!string.IsNullOrWhiteSpace(row.MaLo) && existingMaPhieu.Contains(row.MaPhieu))
                row.Errors.Add($"Mã phiếu {row.MaPhieu} đã tồn tại trong hệ thống.");

            var newCapacity = row.NewBarns.Sum(barn => (long)barn.SucChua);
            if (row.Errors.Count == 0 && newCapacity > remainingFarmCapacity)
                row.Errors.Add($"Các chuồng mới cần sức chứa {newCapacity:N0} con, vượt quá {remainingFarmCapacity:N0} con còn lại của toàn trại.");

            row.Status = row.Errors.Count > 0 ? LoNuoiImportStatus.Loi : LoNuoiImportStatus.HopLe;
            if (row.Status == LoNuoiImportStatus.HopLe)
            {
                remainingFarmCapacity -= newCapacity;
                if (barns.Count == 0)
                    row.Warnings.Add("Sẽ tạo lô chưa gắn chuồng. Có thể ghi sổ ngay và gắn chuồng sau.");
                foreach (var barn in row.NewBarns)
                    row.Warnings.Add($"Sẽ tạo chuồng {barn.MaChuong} – {barn.TenChuong}, sức chứa {barn.SucChua} con.");
                foreach (var barn in barns)
                    seenChuong[barn.MaChuong] = row.RowNumber;
            }
        }
    }
}

