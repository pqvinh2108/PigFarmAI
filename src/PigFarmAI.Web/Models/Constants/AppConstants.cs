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

/// <summary>
/// Mã phạm vi hỏi đáp AI (tối đa 12 ký tự, khớp cột LichSuHoiDapAIs.PhamVi).
/// </summary>
public static class PhamViAIConstants
{
    /// <summary>06.01 · Hỏi về chủ đề chung (mọi vai trò nghiệp vụ). Không đọc dữ liệu trại.</summary>
    public const string Chung = "CHUNG";
    /// <summary>06.02 · Tra cứu dữ liệu một lô nuôi (mọi vai trò nghiệp vụ, theo quyền xem lô).</summary>
    public const string MotLo = "MOT_LO";
    /// <summary>06.03 · Tổng hợp các lô có phân công đang hiệu lực (Quản lý).</summary>
    public const string LoPhuTrach = "LO_PHU_TRACH";
    /// <summary>06.04 · Công việc được giao của chính tài khoản (Nhân viên).</summary>
    public const string ViecCuaToi = "VIEC_CUA_TOI";
    /// <summary>06.05 · Dữ liệu toàn hệ thống, gồm lô đã kết thúc và dữ liệu quản trị được phép (Chủ trại).</summary>
    public const string HeThong = "HE_THONG";
    /// <summary>Mã tổng hợp cũ: các lô đang nuôi trong phạm vi được phép. Chỉ giữ để đọc và tiếp tục lịch sử cũ.</summary>
    public const string ToanTrai = "TOAN_TRAI";

    public static readonly string[] All = [Chung, MotLo, LoPhuTrach, ViecCuaToi, HeThong, ToanTrai];
}

/// <summary>
/// Loại nguồn kiểm chứng đính kèm câu trả lời AI (NguonHoiDapAIs.LoaiNguon).
/// </summary>
public static class LoaiNguonAIConstants
{
    public const string Phieu = "PHIEU";
    public const string PhanCong = "PHAN_CONG";
    public const string NhatKy = "NHAT_KY";
    public const string KyKhoa = "KY_KHOA";
    public const string KeHoachCam = "KE_HOACH_CAM";
    public const string TaiKhoan = "TAI_KHOAN";
    public const string TongHop = "TONG_HOP";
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
    public const string XuLyCanhBaoThuY = "XU_LY_CANH_BAO_THU_Y";
    public const string XuLyCanhBaoHaoHut = "XU_LY_CANH_BAO_HAO_HUT";
    public const string CapNhatTaiChinhLo = "CAP_NHAT_TAI_CHINH_LO";
    public const string ThemChiPhiLo = "THEM_CHI_PHI_LO";
    public const string XoaChiPhiLo = "XOA_CHI_PHI_LO";
}

public static class FarmCapacityConstants
{
    public const int DefaultBarnCapacity = 100;
    public const int DefaultTotalFarmCapacity = 2000;
}


