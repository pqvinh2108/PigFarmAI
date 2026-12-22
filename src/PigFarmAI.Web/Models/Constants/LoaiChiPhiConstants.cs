namespace PigFarmAI.Web.Models.Constants;

public static class LoaiChiPhiConstants
{
    public const string Cam = "CAM";
    public const string ChuaBenh = "CHUA_BENH";
    public const string NhanCong = "NHAN_CONG";
    public const string Khac = "KHAC";

    public static readonly string[] All = [Cam, ChuaBenh, NhanCong, Khac];

    public static string GetLabel(string? loai) => loai switch
    {
        Cam => "Tiền cám thức ăn",
        ChuaBenh => "Chữa bệnh & thuốc thú y",
        NhanCong => "Công thuê nhân viên",
        Khac => "Chi phí khác phát sinh",
        _ => loai ?? "Khác"
    };
}

