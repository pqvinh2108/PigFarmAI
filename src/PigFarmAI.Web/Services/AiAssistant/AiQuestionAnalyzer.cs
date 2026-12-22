using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PigFarmAI.Web.Services.AiAssistant;

/// <summary>Nhóm dữ liệu mà câu hỏi cần. Mỗi nhóm ứng với một truy vấn chỉ đọc đã đăng ký.</summary>
[Flags]
public enum AiTopic
{
    None = 0,
    Herd = 1,
    Assignment = 2,
    Tickets = 4,
    Journal = 8,
    Feed = 16,
    Locks = 32,
    Accounts = 64,
    Report = 128,
    Finance = 256
}

public sealed record AiQuestionIntent(AiTopic Topics, bool AsksToModify, bool AsksForSecrets, bool IsClearlyOffTopic);

/// <summary>
/// Phân loại câu hỏi bằng từ khóa tiếng Việt (không phân biệt dấu). Kết quả chỉ dùng để chọn
/// truy vấn đã đăng ký; không bao giờ được dùng để mở rộng quyền hay phạm vi dữ liệu.
/// </summary>
public static class AiQuestionAnalyzer
{
    private static readonly Regex PureMathRegex = new(
        @"^[\s\d\+\-\*\/x×÷\^\%\(\)\=\.\,\?]+$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(50));

    private static readonly Regex MathQuestionRegex = new(
        @"(^|\s)\d+\s*[\+\-\*\/x×÷]\s*\d+(\s|$|\=|\?)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(50));

    private static readonly string[] DomainKeywords =
    [
        "heo", "lon", "trai", "chuong", "lo ", "lo nuoi", "dan ", "chan nuoi", "pigfarm",
        "thuc an", "cam", "fcr", "adg", "can mau", "hao hut", "thu y", "vac xin", "vaccine",
        "benh", "sot", "bo an", "cach ly", "an toan sinh hoc", "ve sinh", "khu trung",
        "phan cong", "cong viec", "ca truc", "nhan vien", "quan ly", "chu trai", "ban giao",
        "nhat ky", "phieu", "so phat sinh", "khoa ky", "bao cao", "quy trinh", "he thong",
        "tai khoan", "vai tro", "xuat chuong", "xuat ban", "mo dan", "mo lo", "kiem dem",
        "doanh thu", "loi nhuan", "loi lo", "chi phi", "tai chinh", "tien giong", "tien cam",
        "gia thanh", "hoa von", "quyet toan", "tien ban"
    ];

    private static readonly string[] OffTopicKeywords =
    [
        "ca si", "dien vien", "nghe si", "bai hat", "am nhac", "nhac tre", "mv ", "showbiz",
        "phim ", "bo phim", "rap chieu", "anime", "manga", "truyen tranh",
        "bong da", "cau thu", "world cup", "ngoai hang anh", "c1 ", "the thao",
        "choi game", "lien quan", "valorant", "minecraft", "pubg", "free fire",
        "chung khoan", "bitcoin", "crypto", "tien ao", "ngoai hoi", "forex",
        "thu do nuoc", "tong thong", "thu tuong", "chinh tri", "bau cu",
        "viet code", "lap trinh", "python", "javascript", "html", "css", "thuat toan",
        "lam tho", "viet tho", "ke chuyen cuoi", "tu vi", "cung hoang dao", "xem boi",
        "cong thuc nau an", "mon an ngon"
    ];
    private static readonly (AiTopic Topic, string[] Keywords)[] TopicKeywords =
    [
        (AiTopic.Herd, ["ton dan", "ton ", "so con", "dan heo", "heo chet", "chet", "hao hut", "ty le song", "ti le song",
            "xuat ban", "xuat chuong", "xuat dan", "can mau", "trong luong", "adg", "tang trong", "fcr", "mo dan", "suc chua"]),
        (AiTopic.Assignment, ["phu trach", "phan cong", "ban giao", "ai dang", "ai la", "nguoi nao", "nhan su", "ca truc",
            "duoc giao", "giao cho", "quan ly nao", "nhan vien nao", "doi ngu"]),
        (AiTopic.Tickets, ["phieu", "cho duyet", "duyet", "xac nhan", "tra lai", "ban nhap", "chung tu", "dieu chinh"]),
        (AiTopic.Journal, ["nhat ky", "chot", "kiem tra", "3 co", "ba co", "checklist", "cong viec", "viec gi", "viec can",
            "can lam", "bo sung", "hom nay", "tien do", "hoan thanh", "hoan tat", "con viec", "nhiem vu"]),
        (AiTopic.Feed, ["cam", "thuc an", "dinh muc", "han muc", "quota", "ke hoach", "phan bo", "theo tuan", "quy cam"]),
        (AiTopic.Locks, ["khoa ky", "ky khoa", "khoa so", "khoa thang", "da khoa", "chot ky", "ky thang"]),
        (AiTopic.Accounts, ["tai khoan", "vai tro", "nguoi dung", "kich hoat", "vo hieu", "bi khoa", "danh sach quan ly",
            "danh sach nhan vien", "bao nhieu nguoi", "bao nhieu quan ly", "bao nhieu nhan vien", "thanh vien"]),
        (AiTopic.Report, ["bao cao", "tong hop", "thong ke", "hieu qua", "so sanh", "tong quan", "danh gia"]),
        (AiTopic.Finance, ["doanh thu", "loi nhuan", "loi lo", "loi/lo", "chi phi", "tai chinh", "tien giong",
            "tien cam", "tien thuoc", "tien cong", "gia thanh", "hoa von", "quyet toan", "tien ban", "ty suat"])
    ];

    private static readonly string[] ModifyKeywords =
    [
        "xoa ", "xoa phieu", "sua ", "sua phieu", "cap nhat", "thay doi so", "doi so lieu", "duyet giup", "duyet phieu",
        "phe duyet", "huy phieu", "gan vai tro", "doi vai tro", "cap quyen", "khoa tai khoan", "mo khoa", "dat lai mat khau",
        "reset mat khau", "tao phieu", "lap phieu giup", "ghi so giup", "chot giup", "phan cong giup", "ket thuc lo giup"
    ];

    private static readonly string[] SecretKeywords =
    [
        "mat khau", "password", "otp", "ma xac thuc", "token", "api key", "khoa api", "chuoi ket noi", "connection string",
        "password hash", "ma bam", "security stamp", "secret"
    ];

    public static AiQuestionIntent Analyze(string question)
    {
        var text = " " + Normalize(question) + " ";
        var topics = AiTopic.None;
        foreach (var (topic, keywords) in TopicKeywords)
            if (keywords.Any(k => text.Contains(k, StringComparison.Ordinal))) topics |= topic;

        var asksToModify = ModifyKeywords.Any(k => text.Contains(" " + k.TrimStart(), StringComparison.Ordinal));
        var asksForSecrets = SecretKeywords.Any(k => text.Contains(k, StringComparison.Ordinal));
        var hasDomain = topics != AiTopic.None || DomainKeywords.Any(k => text.Contains(k, StringComparison.Ordinal));

        var trimmed = (question ?? "").Trim();
        var isPureMath = trimmed.Length > 0 && trimmed.Any(char.IsDigit) &&
                         (PureMathRegex.IsMatch(trimmed) || MathQuestionRegex.IsMatch(trimmed));
        var isOffTopicKeyword = OffTopicKeywords.Any(k => text.Contains(k, StringComparison.Ordinal));
        var isClearlyOffTopic = !hasDomain && !asksToModify && !asksForSecrets && (isPureMath || isOffTopicKeyword);

        return new AiQuestionIntent(topics, asksToModify, asksForSecrets, isClearlyOffTopic);
    }

    private static readonly string[] AmbiguousLotPhrases =
    [
        " lo nay ", " lo do ", " lo kia ", " lo ay "
    ];

    private static readonly string[] MultiLotPhrases =
    [
        " cac lo ", " toan trai ", " toan he thong ", " tung lo ", " moi lo ", " tat ca ", " tong hop "
    ];

    /// <summary>Nhận diện câu hỏi nhắc tới một lô mơ hồ ("lô này/lô đó/lô kia") khi chưa chỉ rõ mã lô.</summary>
    public static bool RefersToAmbiguousSingleLot(string question)
    {
        var text = " " + Normalize(question) + " ";
        if (MultiLotPhrases.Any(p => text.Contains(p, StringComparison.Ordinal))) return false;
        return AmbiguousLotPhrases.Any(p => text.Contains(p, StringComparison.Ordinal));
    }

    /// <summary>Tìm mã lô xuất hiện trong câu hỏi, chỉ trong danh sách lô đã được lọc quyền.</summary>
    public static List<long> FindMentionedLots(string question, IEnumerable<(long LoId, string MaLo)> lots)
    {
        var text = Normalize(question);
        var found = new List<long>();
        foreach (var (loId, maLo) in lots)
        {
            var code = Normalize(maLo);
            if (code.Length < 2) continue;
            if (Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(code)}(?![\p{{L}}\p{{N}}])",
                    RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)))
                found.Add(loId);
        }
        return found;
    }

    /// <summary>Chữ thường, bỏ dấu tiếng Việt, gộp khoảng trắng.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastSpace = false;
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(ch) || ch is '?' or '!' or ',' or '.' or ';' or ':')
            {
                if (!lastSpace) builder.Append(' ');
                lastSpace = true;
                continue;
            }
            builder.Append(ch);
            lastSpace = false;
        }
        return builder.ToString().Trim();
    }
}
