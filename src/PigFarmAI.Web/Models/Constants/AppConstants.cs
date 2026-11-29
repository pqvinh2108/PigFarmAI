namespace PigFarmAI.Web.Models.Constants;

public static class AppRoles
{
    public const string Admin = "ADMIN";
    public const string ChuTrai = "CHUTRAI";
    public const string QuanLy = "QUANLY";
    public const string NhanVien = "NHANVIEN";

    public static readonly string[] AllRoles = [Admin, ChuTrai, QuanLy, NhanVien];
}

public static class LoaiPhieuConstants
{
    public const string MoLo = "MO_LO";
    public const string ChamSoc = "CHAM_SOC";
    public const string CanMau = "CAN_MAU";
    public const string KiemDem = "KIEM_DEM";
    public const string XuatBan = "XUAT_BAN";
    public const string DieuChinh = "DIEU_CHINH";
    public const string KetThucLo = "KET_THUC_LO";
    public const string MoLaiLo = "MO_LAI_LO";

    public static bool IsLifecycle(string type) => type is KetThucLo or MoLaiLo;

    public static bool RequiresIndividualReview(string type) => type is MoLo or XuatBan or DieuChinh || IsLifecycle(type);
}

public static class TrangThaiPhieuConstants
{
    public const string Nhap = "NHAP";
    public const string ChoXacNhan = "CHO_XAC_NHAN";
    public const string ChinhThuc = "CHINH_THUC";
    public const string TraLai = "TRA_LAI";
    public const string Huy = "HUY";
}

public static class LoaiGhiNhanConstants
{
    public const string MoDan = "MO_DAN";
    public const string Cam = "CAM";
    public const string Chet = "CHET";
    public const string QuanSat = "QUAN_SAT";
    public const string CanMau = "CAN_MAU";
    public const string KiemDem = "KIEM_DEM";
    public const string XuatDan = "XUAT_DAN";
}

public static class PhamViAIConstants
{
    public const string Chung = "CHUNG";
    public const string MotLo = "MOT_LO";
    public const string ToanTrai = "TOAN_TRAI";
}

public static class TrangThaiDotNhapConstants
{
    public const string DangXuLy = "DANG_XU_LY";
    public const string HoanTat = "HOAN_TAT";
    public const string MotPhan = "MOT_PHAN";
    public const string ThatBai = "THAT_BAI";
}

public static class TrangThaiAIConstants
{
    public const string DangXuLy = "DANG_XU_LY";
    public const string ThanhCong = "THANH_CONG";
    public const string ThatBai = "THAT_BAI";
}

public static class LichSuHanhDongConstants
{
    public const string TaoMoi = "TAO_MOI";
    public const string CapNhat = "CAP_NHAT";
    public const string GuiXacNhan = "GUI_XAC_NHAN";
    public const string PheDuyet = "PHE_DUYET";
    public const string TraLai = "TRA_LAI";
    public const string Huy = "HUY";
    public const string GhiSo = "GHI_SO";
    public const string ChotNgay = "CHOT_NGAY";
    public const string BoChotNgay = "BO_CHOT_NGAY";
    public const string NhapExcel = "NHAP_EXCEL";
}


