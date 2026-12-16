using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class VietHoaTenBangVaCot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ButToanDaos_ButToanGocs_ButToanGocId",
                table: "ButToanDaos");

            migrationBuilder.DropForeignKey(
                name: "FK_ButToanDaos_SoPhatSinhs_ButToanId",
                table: "ButToanDaos");

            migrationBuilder.DropForeignKey(
                name: "FK_ButToanGocs_ChiTietGhiNhans_ChiTietId",
                table: "ButToanGocs");

            migrationBuilder.DropForeignKey(
                name: "FK_ButToanGocs_SoPhatSinhs_ButToanId",
                table: "ButToanGocs");

            migrationBuilder.DropForeignKey(
                name: "FK_ChiTietGhiNhans_PhieuNghiepVus_PhieuId",
                table: "ChiTietGhiNhans");

            migrationBuilder.DropForeignKey(
                name: "FK_DeXuatCamTuans_LoNuois_LoId",
                table: "DeXuatCamTuans");

            migrationBuilder.DropForeignKey(
                name: "FK_HoSoTaiChinhLos_AspNetUsers_NguoiCapNhatId",
                table: "HoSoTaiChinhLos");

            migrationBuilder.DropForeignKey(
                name: "FK_HoSoTaiChinhLos_LoNuois_LoId",
                table: "HoSoTaiChinhLos");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiCapNhatId",
                table: "KeHoachCams");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiPhanChiaId",
                table: "KeHoachCams");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCams_LoNuois_LoId",
                table: "KeHoachCams");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCamTuans_KeHoachCams_KeHoachId",
                table: "KeHoachCamTuans");

            migrationBuilder.DropForeignKey(
                name: "FK_KhoanChiPhiLos_AspNetUsers_NguoiTaoId",
                table: "KhoanChiPhiLos");

            migrationBuilder.DropForeignKey(
                name: "FK_KhoanChiPhiLos_LoNuois_LoId",
                table: "KhoanChiPhiLos");

            migrationBuilder.DropForeignKey(
                name: "FK_KyKhoas_AspNetUsers_NguoiKhoaId",
                table: "KyKhoas");

            migrationBuilder.DropForeignKey(
                name: "FK_KyKhoas_LoNuois_LoId",
                table: "KyKhoas");

            migrationBuilder.DropForeignKey(
                name: "FK_LichSuHoiDapAIs_AspNetUsers_NguoiDungId",
                table: "LichSuHoiDapAIs");

            migrationBuilder.DropForeignKey(
                name: "FK_LichSuXuLys_AspNetUsers_NguoiDungId",
                table: "LichSuXuLys");

            migrationBuilder.DropForeignKey(
                name: "FK_LichSuXuLys_PhieuNghiepVus_PhieuId",
                table: "LichSuXuLys");

            migrationBuilder.DropForeignKey(
                name: "FK_LoNuoiChuongs_Chuongs_ChuongId",
                table: "LoNuoiChuongs");

            migrationBuilder.DropForeignKey(
                name: "FK_LoNuoiChuongs_LoNuois_LoId",
                table: "LoNuoiChuongs");

            migrationBuilder.DropForeignKey(
                name: "FK_NguonHoiDapAIs_LichSuHoiDapAIs_LichSuId",
                table: "NguonHoiDapAIs");

            migrationBuilder.DropForeignKey(
                name: "FK_NhatKyNgays_AspNetUsers_NguoiChotId",
                table: "NhatKyNgays");

            migrationBuilder.DropForeignKey(
                name: "FK_NhatKyNgays_LoNuois_LoId",
                table: "NhatKyNgays");

            migrationBuilder.DropForeignKey(
                name: "FK_PhanCongs_AspNetUsers_NguoiDungId",
                table: "PhanCongs");

            migrationBuilder.DropForeignKey(
                name: "FK_PhanCongs_LoNuois_LoId",
                table: "PhanCongs");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuDieuChinhs_PhieuNghiepVus_PhieuGocId",
                table: "PhieuDieuChinhs");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuDieuChinhs_PhieuNghiepVus_PhieuId",
                table: "PhieuDieuChinhs");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVus_AspNetUsers_NguoiLapId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVus_AspNetUsers_NguoiXacNhanId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVus_LoNuois_LoGocId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropForeignKey(
                name: "FK_SoPhatSinhs_PhieuNghiepVus_PhieuCanCuId",
                table: "SoPhatSinhs");

            migrationBuilder.DropForeignKey(
                name: "FK_TepDinhKems_PhieuNghiepVus_PhieuId",
                table: "TepDinhKems");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TepDinhKems",
                table: "TepDinhKems");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SoPhatSinhs",
                table: "SoPhatSinhs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PhieuNghiepVus",
                table: "PhieuNghiepVus");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PhieuDieuChinhs",
                table: "PhieuDieuChinhs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PhanCongs",
                table: "PhanCongs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKySuDungAIs",
                table: "NhatKySuDungAIs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKyNgays",
                table: "NhatKyNgays");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKyDangNhaps",
                table: "NhatKyDangNhaps");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NguonHoiDapAIs",
                table: "NguonHoiDapAIs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LoNuois",
                table: "LoNuois");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LoNuoiChuongs",
                table: "LoNuoiChuongs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LichSuXuLys",
                table: "LichSuXuLys");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LichSuHoiDapAIs",
                table: "LichSuHoiDapAIs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KyKhoas",
                table: "KyKhoas");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KhoanChiPhiLos",
                table: "KhoanChiPhiLos");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KeHoachCamTuans",
                table: "KeHoachCamTuans");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KeHoachCams",
                table: "KeHoachCams");

            migrationBuilder.DropCheckConstraint(
                name: "CK_KeHoachCam_QuotaDuong",
                table: "KeHoachCams");

            migrationBuilder.DropPrimaryKey(
                name: "PK_HoSoTaiChinhLos",
                table: "HoSoTaiChinhLos");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DeXuatCamTuans",
                table: "DeXuatCamTuans");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Chuongs",
                table: "Chuongs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ChiTietGhiNhans",
                table: "ChiTietGhiNhans");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CauHinhHeThongs",
                table: "CauHinhHeThongs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ButToanGocs",
                table: "ButToanGocs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ButToanDaos",
                table: "ButToanDaos");

            migrationBuilder.RenameTable(
                name: "TepDinhKems",
                newName: "TepDinhKem");

            migrationBuilder.RenameTable(
                name: "SoPhatSinhs",
                newName: "SoPhatSinh");

            migrationBuilder.RenameTable(
                name: "PhieuNghiepVus",
                newName: "PhieuNghiepVu");

            migrationBuilder.RenameTable(
                name: "PhieuDieuChinhs",
                newName: "PhieuDieuChinh");

            migrationBuilder.RenameTable(
                name: "PhanCongs",
                newName: "PhanCong");

            migrationBuilder.RenameTable(
                name: "NhatKySuDungAIs",
                newName: "NhatKySuDungAI");

            migrationBuilder.RenameTable(
                name: "NhatKyNgays",
                newName: "NhatKyNgay");

            migrationBuilder.RenameTable(
                name: "NhatKyDangNhaps",
                newName: "NhatKyDangNhap");

            migrationBuilder.RenameTable(
                name: "NguonHoiDapAIs",
                newName: "NguonHoiDapAI");

            migrationBuilder.RenameTable(
                name: "LoNuois",
                newName: "LoNuoi");

            migrationBuilder.RenameTable(
                name: "LoNuoiChuongs",
                newName: "LoNuoiChuong");

            migrationBuilder.RenameTable(
                name: "LichSuXuLys",
                newName: "LichSuXuLy");

            migrationBuilder.RenameTable(
                name: "LichSuHoiDapAIs",
                newName: "LichSuHoiDapAI");

            migrationBuilder.RenameTable(
                name: "KyKhoas",
                newName: "KyKhoa");

            migrationBuilder.RenameTable(
                name: "KhoanChiPhiLos",
                newName: "KhoanChiPhiLo");

            migrationBuilder.RenameTable(
                name: "KeHoachCamTuans",
                newName: "KeHoachCamTuan");

            migrationBuilder.RenameTable(
                name: "KeHoachCams",
                newName: "KeHoachCam");

            migrationBuilder.RenameTable(
                name: "HoSoTaiChinhLos",
                newName: "HoSoTaiChinhLo");

            migrationBuilder.RenameTable(
                name: "DeXuatCamTuans",
                newName: "DeXuatCamTuan");

            migrationBuilder.RenameTable(
                name: "Chuongs",
                newName: "Chuong");

            migrationBuilder.RenameTable(
                name: "ChiTietGhiNhans",
                newName: "ChiTietGhiNhan");

            migrationBuilder.RenameTable(
                name: "CauHinhHeThongs",
                newName: "CauHinhHeThong");

            migrationBuilder.RenameTable(
                name: "ButToanGocs",
                newName: "ButToanGoc");

            migrationBuilder.RenameTable(
                name: "ButToanDaos",
                newName: "ButToanDao");

            migrationBuilder.RenameColumn(
                name: "ContentType",
                table: "TepDinhKem",
                newName: "LoaiNoiDung");

            migrationBuilder.RenameIndex(
                name: "IX_TepDinhKems_PhieuId",
                table: "TepDinhKem",
                newName: "IX_TepDinhKem_PhieuId");

            migrationBuilder.RenameIndex(
                name: "IX_SoPhatSinhs_PhieuCanCuId",
                table: "SoPhatSinh",
                newName: "IX_SoPhatSinh_PhieuCanCuId");

            migrationBuilder.RenameColumn(
                name: "RowVersion",
                table: "PhieuNghiepVu",
                newName: "PhienBanDong");

            migrationBuilder.RenameColumn(
                name: "RequestKey",
                table: "PhieuNghiepVu",
                newName: "KhoaYeuCau");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVus_RequestKey",
                table: "PhieuNghiepVu",
                newName: "IX_PhieuNghiepVu_KhoaYeuCau");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVus_NguoiXacNhanId",
                table: "PhieuNghiepVu",
                newName: "IX_PhieuNghiepVu_NguoiXacNhanId");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVus_NguoiLapId",
                table: "PhieuNghiepVu",
                newName: "IX_PhieuNghiepVu_NguoiLapId");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVus_MaPhieu",
                table: "PhieuNghiepVu",
                newName: "IX_PhieuNghiepVu_MaPhieu");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVus_LoGocId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVu",
                newName: "IX_PhieuNghiepVu_LoGocId_TrangThai_LoaiPhieu");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuDieuChinhs_PhieuGocId",
                table: "PhieuDieuChinh",
                newName: "IX_PhieuDieuChinh_PhieuGocId");

            migrationBuilder.RenameIndex(
                name: "IX_PhanCongs_NguoiDungId_LoId_TuLuc_DenLuc",
                table: "PhanCong",
                newName: "IX_PhanCong_NguoiDungId_LoId_TuLuc_DenLuc");

            migrationBuilder.RenameIndex(
                name: "IX_PhanCongs_LoId",
                table: "PhanCong",
                newName: "IX_PhanCong_LoId");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "NhatKySuDungAI",
                newName: "NguoiDungId");

            migrationBuilder.RenameColumn(
                name: "TotalTokens",
                table: "NhatKySuDungAI",
                newName: "TongSoToken");

            migrationBuilder.RenameColumn(
                name: "StatusCode",
                table: "NhatKySuDungAI",
                newName: "MaTrangThai");

            migrationBuilder.RenameColumn(
                name: "OutputTokens",
                table: "NhatKySuDungAI",
                newName: "SoTokenDauRa");

            migrationBuilder.RenameColumn(
                name: "OccurredUtc",
                table: "NhatKySuDungAI",
                newName: "ThoiDiemUtc");

            migrationBuilder.RenameColumn(
                name: "Model",
                table: "NhatKySuDungAI",
                newName: "MoHinh");

            migrationBuilder.RenameColumn(
                name: "InputTokens",
                table: "NhatKySuDungAI",
                newName: "SoTokenDauVao");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKySuDungAIs_UserId_OccurredUtc",
                table: "NhatKySuDungAI",
                newName: "IX_NhatKySuDungAI_NguoiDungId_ThoiDiemUtc");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKySuDungAIs_OccurredUtc_Id",
                table: "NhatKySuDungAI",
                newName: "IX_NhatKySuDungAI_ThoiDiemUtc_Id");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyNgays_NguoiChotId",
                table: "NhatKyNgay",
                newName: "IX_NhatKyNgay_NguoiChotId");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyNgays_LoId_Ngay",
                table: "NhatKyNgay",
                newName: "IX_NhatKyNgay_LoId_Ngay");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "NhatKyDangNhap",
                newName: "NguoiDungId");

            migrationBuilder.RenameColumn(
                name: "Result",
                table: "NhatKyDangNhap",
                newName: "KetQua");

            migrationBuilder.RenameColumn(
                name: "OperatingSystem",
                table: "NhatKyDangNhap",
                newName: "HeDieuHanh");

            migrationBuilder.RenameColumn(
                name: "OccurredUtc",
                table: "NhatKyDangNhap",
                newName: "ThoiDiemUtc");

            migrationBuilder.RenameColumn(
                name: "Device",
                table: "NhatKyDangNhap",
                newName: "ThietBi");

            migrationBuilder.RenameColumn(
                name: "Browser",
                table: "NhatKyDangNhap",
                newName: "TrinhDuyet");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyDangNhaps_UserId_Result_OccurredUtc",
                table: "NhatKyDangNhap",
                newName: "IX_NhatKyDangNhap_NguoiDungId_KetQua_ThoiDiemUtc");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyDangNhaps_OccurredUtc_Id",
                table: "NhatKyDangNhap",
                newName: "IX_NhatKyDangNhap_ThoiDiemUtc_Id");

            migrationBuilder.RenameIndex(
                name: "IX_NguonHoiDapAIs_LoId_Ngay",
                table: "NguonHoiDapAI",
                newName: "IX_NguonHoiDapAI_LoId_Ngay");

            migrationBuilder.RenameIndex(
                name: "IX_LoNuois_MaLo",
                table: "LoNuoi",
                newName: "IX_LoNuoi_MaLo");

            migrationBuilder.RenameIndex(
                name: "IX_LoNuoiChuongs_ChuongId",
                table: "LoNuoiChuong",
                newName: "IX_LoNuoiChuong_ChuongId");

            migrationBuilder.RenameIndex(
                name: "IX_LichSuXuLys_PhieuId_ThoiDiem",
                table: "LichSuXuLy",
                newName: "IX_LichSuXuLy_PhieuId_ThoiDiem");

            migrationBuilder.RenameIndex(
                name: "IX_LichSuXuLys_NguoiDungId",
                table: "LichSuXuLy",
                newName: "IX_LichSuXuLy_NguoiDungId");

            migrationBuilder.RenameIndex(
                name: "IX_LichSuHoiDapAIs_NguoiDungId_PhamVi_LoId_KhoaQuyen_Id",
                table: "LichSuHoiDapAI",
                newName: "IX_LichSuHoiDapAI_NguoiDungId_PhamVi_LoId_KhoaQuyen_Id");

            migrationBuilder.RenameIndex(
                name: "IX_KyKhoas_NguoiKhoaId",
                table: "KyKhoa",
                newName: "IX_KyKhoa_NguoiKhoaId");

            migrationBuilder.RenameIndex(
                name: "IX_KyKhoas_LoId_Thang",
                table: "KyKhoa",
                newName: "IX_KyKhoa_LoId_Thang");

            migrationBuilder.RenameIndex(
                name: "IX_KhoanChiPhiLos_NguoiTaoId",
                table: "KhoanChiPhiLo",
                newName: "IX_KhoanChiPhiLo_NguoiTaoId");

            migrationBuilder.RenameIndex(
                name: "IX_KhoanChiPhiLos_LoId_LoaiChiPhi_NgayPhatSinh",
                table: "KhoanChiPhiLo",
                newName: "IX_KhoanChiPhiLo_LoId_LoaiChiPhi_NgayPhatSinh");

            migrationBuilder.RenameColumn(
                name: "WeekBaselineStock",
                table: "KeHoachCam",
                newName: "SoConKhiChiaTuan");

            migrationBuilder.RenameColumn(
                name: "RowVersion",
                table: "KeHoachCam",
                newName: "PhienBanDong");

            migrationBuilder.RenameColumn(
                name: "QuotaKg",
                table: "KeHoachCam",
                newName: "DinhMucKg");

            migrationBuilder.RenameIndex(
                name: "IX_KeHoachCams_NguoiPhanChiaId",
                table: "KeHoachCam",
                newName: "IX_KeHoachCam_NguoiPhanChiaId");

            migrationBuilder.RenameIndex(
                name: "IX_KeHoachCams_NguoiCapNhatId",
                table: "KeHoachCam",
                newName: "IX_KeHoachCam_NguoiCapNhatId");

            migrationBuilder.RenameIndex(
                name: "IX_KeHoachCams_LoId_Thang",
                table: "KeHoachCam",
                newName: "IX_KeHoachCam_LoId_Thang");

            migrationBuilder.RenameIndex(
                name: "IX_HoSoTaiChinhLos_NguoiCapNhatId",
                table: "HoSoTaiChinhLo",
                newName: "IX_HoSoTaiChinhLo_NguoiCapNhatId");

            migrationBuilder.RenameIndex(
                name: "IX_HoSoTaiChinhLos_LoId",
                table: "HoSoTaiChinhLo",
                newName: "IX_HoSoTaiChinhLo_LoId");

            migrationBuilder.RenameColumn(
                name: "RowVersion",
                table: "DeXuatCamTuan",
                newName: "PhienBanDong");

            migrationBuilder.RenameIndex(
                name: "IX_DeXuatCamTuans_LoId",
                table: "DeXuatCamTuan",
                newName: "IX_DeXuatCamTuan_LoId");

            migrationBuilder.RenameIndex(
                name: "IX_Chuongs_MaChuong",
                table: "Chuong",
                newName: "IX_Chuong_MaChuong");

            migrationBuilder.RenameIndex(
                name: "IX_ChiTietGhiNhans_PhieuId_STT",
                table: "ChiTietGhiNhan",
                newName: "IX_ChiTietGhiNhan_PhieuId_STT");

            migrationBuilder.RenameIndex(
                name: "IX_ChiTietGhiNhans_LoaiGhiNhan_PhatSinhLuc_PhieuId",
                table: "ChiTietGhiNhan",
                newName: "IX_ChiTietGhiNhan_LoaiGhiNhan_PhatSinhLuc_PhieuId");

            migrationBuilder.RenameIndex(
                name: "IX_ButToanGocs_ChiTietId",
                table: "ButToanGoc",
                newName: "IX_ButToanGoc_ChiTietId");

            migrationBuilder.RenameIndex(
                name: "IX_ButToanDaos_ButToanGocId",
                table: "ButToanDao",
                newName: "IX_ButToanDao_ButToanGocId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TepDinhKem",
                table: "TepDinhKem",
                column: "TepId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SoPhatSinh",
                table: "SoPhatSinh",
                column: "ButToanId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PhieuNghiepVu",
                table: "PhieuNghiepVu",
                column: "PhieuId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PhieuDieuChinh",
                table: "PhieuDieuChinh",
                column: "PhieuId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PhanCong",
                table: "PhanCong",
                column: "PhanCongId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKySuDungAI",
                table: "NhatKySuDungAI",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKyNgay",
                table: "NhatKyNgay",
                column: "NhatKyId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKyDangNhap",
                table: "NhatKyDangNhap",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NguonHoiDapAI",
                table: "NguonHoiDapAI",
                columns: new[] { "LichSuId", "ThuTu" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LoNuoi",
                table: "LoNuoi",
                column: "LoId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LoNuoiChuong",
                table: "LoNuoiChuong",
                columns: new[] { "LoId", "ChuongId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LichSuXuLy",
                table: "LichSuXuLy",
                column: "LichSuId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LichSuHoiDapAI",
                table: "LichSuHoiDapAI",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_KyKhoa",
                table: "KyKhoa",
                column: "KyId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_KhoanChiPhiLo",
                table: "KhoanChiPhiLo",
                column: "ChiPhiId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_KeHoachCamTuan",
                table: "KeHoachCamTuan",
                columns: new[] { "KeHoachId", "TuanSo" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_KeHoachCam",
                table: "KeHoachCam",
                column: "KeHoachId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_HoSoTaiChinhLo",
                table: "HoSoTaiChinhLo",
                column: "HoSoId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeXuatCamTuan",
                table: "DeXuatCamTuan",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Chuong",
                table: "Chuong",
                column: "ChuongId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ChiTietGhiNhan",
                table: "ChiTietGhiNhan",
                column: "ChiTietId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CauHinhHeThong",
                table: "CauHinhHeThong",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ButToanGoc",
                table: "ButToanGoc",
                column: "ButToanId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ButToanDao",
                table: "ButToanDao",
                column: "ButToanId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_KeHoachCam_DinhMucDuong",
                table: "KeHoachCam",
                sql: "[DinhMucKg] >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanDao_ButToanGoc_ButToanGocId",
                table: "ButToanDao",
                column: "ButToanGocId",
                principalTable: "ButToanGoc",
                principalColumn: "ButToanId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanDao_SoPhatSinh_ButToanId",
                table: "ButToanDao",
                column: "ButToanId",
                principalTable: "SoPhatSinh",
                principalColumn: "ButToanId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanGoc_ChiTietGhiNhan_ChiTietId",
                table: "ButToanGoc",
                column: "ChiTietId",
                principalTable: "ChiTietGhiNhan",
                principalColumn: "ChiTietId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanGoc_SoPhatSinh_ButToanId",
                table: "ButToanGoc",
                column: "ButToanId",
                principalTable: "SoPhatSinh",
                principalColumn: "ButToanId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ChiTietGhiNhan_PhieuNghiepVu_PhieuId",
                table: "ChiTietGhiNhan",
                column: "PhieuId",
                principalTable: "PhieuNghiepVu",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DeXuatCamTuan_LoNuoi_LoId",
                table: "DeXuatCamTuan",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_HoSoTaiChinhLo_AspNetUsers_NguoiCapNhatId",
                table: "HoSoTaiChinhLo",
                column: "NguoiCapNhatId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HoSoTaiChinhLo_LoNuoi_LoId",
                table: "HoSoTaiChinhLo",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCam_AspNetUsers_NguoiCapNhatId",
                table: "KeHoachCam",
                column: "NguoiCapNhatId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCam_AspNetUsers_NguoiPhanChiaId",
                table: "KeHoachCam",
                column: "NguoiPhanChiaId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCam_LoNuoi_LoId",
                table: "KeHoachCam",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCamTuan_KeHoachCam_KeHoachId",
                table: "KeHoachCamTuan",
                column: "KeHoachId",
                principalTable: "KeHoachCam",
                principalColumn: "KeHoachId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_KhoanChiPhiLo_AspNetUsers_NguoiTaoId",
                table: "KhoanChiPhiLo",
                column: "NguoiTaoId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KhoanChiPhiLo_LoNuoi_LoId",
                table: "KhoanChiPhiLo",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KyKhoa_AspNetUsers_NguoiKhoaId",
                table: "KyKhoa",
                column: "NguoiKhoaId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KyKhoa_LoNuoi_LoId",
                table: "KyKhoa",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuHoiDapAI_AspNetUsers_NguoiDungId",
                table: "LichSuHoiDapAI",
                column: "NguoiDungId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuXuLy_AspNetUsers_NguoiDungId",
                table: "LichSuXuLy",
                column: "NguoiDungId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuXuLy_PhieuNghiepVu_PhieuId",
                table: "LichSuXuLy",
                column: "PhieuId",
                principalTable: "PhieuNghiepVu",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_LoNuoiChuong_Chuong_ChuongId",
                table: "LoNuoiChuong",
                column: "ChuongId",
                principalTable: "Chuong",
                principalColumn: "ChuongId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LoNuoiChuong_LoNuoi_LoId",
                table: "LoNuoiChuong",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_NguonHoiDapAI_LichSuHoiDapAI_LichSuId",
                table: "NguonHoiDapAI",
                column: "LichSuId",
                principalTable: "LichSuHoiDapAI",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_NhatKyNgay_AspNetUsers_NguoiChotId",
                table: "NhatKyNgay",
                column: "NguoiChotId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NhatKyNgay_LoNuoi_LoId",
                table: "NhatKyNgay",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhanCong_AspNetUsers_NguoiDungId",
                table: "PhanCong",
                column: "NguoiDungId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhanCong_LoNuoi_LoId",
                table: "PhanCong",
                column: "LoId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuDieuChinh_PhieuNghiepVu_PhieuGocId",
                table: "PhieuDieuChinh",
                column: "PhieuGocId",
                principalTable: "PhieuNghiepVu",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuDieuChinh_PhieuNghiepVu_PhieuId",
                table: "PhieuDieuChinh",
                column: "PhieuId",
                principalTable: "PhieuNghiepVu",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVu_AspNetUsers_NguoiLapId",
                table: "PhieuNghiepVu",
                column: "NguoiLapId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVu_AspNetUsers_NguoiXacNhanId",
                table: "PhieuNghiepVu",
                column: "NguoiXacNhanId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVu_LoNuoi_LoGocId",
                table: "PhieuNghiepVu",
                column: "LoGocId",
                principalTable: "LoNuoi",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SoPhatSinh_PhieuNghiepVu_PhieuCanCuId",
                table: "SoPhatSinh",
                column: "PhieuCanCuId",
                principalTable: "PhieuNghiepVu",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TepDinhKem_PhieuNghiepVu_PhieuId",
                table: "TepDinhKem",
                column: "PhieuId",
                principalTable: "PhieuNghiepVu",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Cascade);
            CapNhatLienKet(migrationBuilder, "PhieuNghiepVu", "PhieuDieuChinh");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ButToanDao_ButToanGoc_ButToanGocId",
                table: "ButToanDao");

            migrationBuilder.DropForeignKey(
                name: "FK_ButToanDao_SoPhatSinh_ButToanId",
                table: "ButToanDao");

            migrationBuilder.DropForeignKey(
                name: "FK_ButToanGoc_ChiTietGhiNhan_ChiTietId",
                table: "ButToanGoc");

            migrationBuilder.DropForeignKey(
                name: "FK_ButToanGoc_SoPhatSinh_ButToanId",
                table: "ButToanGoc");

            migrationBuilder.DropForeignKey(
                name: "FK_ChiTietGhiNhan_PhieuNghiepVu_PhieuId",
                table: "ChiTietGhiNhan");

            migrationBuilder.DropForeignKey(
                name: "FK_DeXuatCamTuan_LoNuoi_LoId",
                table: "DeXuatCamTuan");

            migrationBuilder.DropForeignKey(
                name: "FK_HoSoTaiChinhLo_AspNetUsers_NguoiCapNhatId",
                table: "HoSoTaiChinhLo");

            migrationBuilder.DropForeignKey(
                name: "FK_HoSoTaiChinhLo_LoNuoi_LoId",
                table: "HoSoTaiChinhLo");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCam_AspNetUsers_NguoiCapNhatId",
                table: "KeHoachCam");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCam_AspNetUsers_NguoiPhanChiaId",
                table: "KeHoachCam");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCam_LoNuoi_LoId",
                table: "KeHoachCam");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCamTuan_KeHoachCam_KeHoachId",
                table: "KeHoachCamTuan");

            migrationBuilder.DropForeignKey(
                name: "FK_KhoanChiPhiLo_AspNetUsers_NguoiTaoId",
                table: "KhoanChiPhiLo");

            migrationBuilder.DropForeignKey(
                name: "FK_KhoanChiPhiLo_LoNuoi_LoId",
                table: "KhoanChiPhiLo");

            migrationBuilder.DropForeignKey(
                name: "FK_KyKhoa_AspNetUsers_NguoiKhoaId",
                table: "KyKhoa");

            migrationBuilder.DropForeignKey(
                name: "FK_KyKhoa_LoNuoi_LoId",
                table: "KyKhoa");

            migrationBuilder.DropForeignKey(
                name: "FK_LichSuHoiDapAI_AspNetUsers_NguoiDungId",
                table: "LichSuHoiDapAI");

            migrationBuilder.DropForeignKey(
                name: "FK_LichSuXuLy_AspNetUsers_NguoiDungId",
                table: "LichSuXuLy");

            migrationBuilder.DropForeignKey(
                name: "FK_LichSuXuLy_PhieuNghiepVu_PhieuId",
                table: "LichSuXuLy");

            migrationBuilder.DropForeignKey(
                name: "FK_LoNuoiChuong_Chuong_ChuongId",
                table: "LoNuoiChuong");

            migrationBuilder.DropForeignKey(
                name: "FK_LoNuoiChuong_LoNuoi_LoId",
                table: "LoNuoiChuong");

            migrationBuilder.DropForeignKey(
                name: "FK_NguonHoiDapAI_LichSuHoiDapAI_LichSuId",
                table: "NguonHoiDapAI");

            migrationBuilder.DropForeignKey(
                name: "FK_NhatKyNgay_AspNetUsers_NguoiChotId",
                table: "NhatKyNgay");

            migrationBuilder.DropForeignKey(
                name: "FK_NhatKyNgay_LoNuoi_LoId",
                table: "NhatKyNgay");

            migrationBuilder.DropForeignKey(
                name: "FK_PhanCong_AspNetUsers_NguoiDungId",
                table: "PhanCong");

            migrationBuilder.DropForeignKey(
                name: "FK_PhanCong_LoNuoi_LoId",
                table: "PhanCong");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuDieuChinh_PhieuNghiepVu_PhieuGocId",
                table: "PhieuDieuChinh");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuDieuChinh_PhieuNghiepVu_PhieuId",
                table: "PhieuDieuChinh");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVu_AspNetUsers_NguoiLapId",
                table: "PhieuNghiepVu");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVu_AspNetUsers_NguoiXacNhanId",
                table: "PhieuNghiepVu");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVu_LoNuoi_LoGocId",
                table: "PhieuNghiepVu");

            migrationBuilder.DropForeignKey(
                name: "FK_SoPhatSinh_PhieuNghiepVu_PhieuCanCuId",
                table: "SoPhatSinh");

            migrationBuilder.DropForeignKey(
                name: "FK_TepDinhKem_PhieuNghiepVu_PhieuId",
                table: "TepDinhKem");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TepDinhKem",
                table: "TepDinhKem");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SoPhatSinh",
                table: "SoPhatSinh");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PhieuNghiepVu",
                table: "PhieuNghiepVu");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PhieuDieuChinh",
                table: "PhieuDieuChinh");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PhanCong",
                table: "PhanCong");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKySuDungAI",
                table: "NhatKySuDungAI");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKyNgay",
                table: "NhatKyNgay");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKyDangNhap",
                table: "NhatKyDangNhap");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NguonHoiDapAI",
                table: "NguonHoiDapAI");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LoNuoiChuong",
                table: "LoNuoiChuong");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LoNuoi",
                table: "LoNuoi");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LichSuXuLy",
                table: "LichSuXuLy");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LichSuHoiDapAI",
                table: "LichSuHoiDapAI");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KyKhoa",
                table: "KyKhoa");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KhoanChiPhiLo",
                table: "KhoanChiPhiLo");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KeHoachCamTuan",
                table: "KeHoachCamTuan");

            migrationBuilder.DropPrimaryKey(
                name: "PK_KeHoachCam",
                table: "KeHoachCam");

            migrationBuilder.DropCheckConstraint(
                name: "CK_KeHoachCam_DinhMucDuong",
                table: "KeHoachCam");

            migrationBuilder.DropPrimaryKey(
                name: "PK_HoSoTaiChinhLo",
                table: "HoSoTaiChinhLo");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DeXuatCamTuan",
                table: "DeXuatCamTuan");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Chuong",
                table: "Chuong");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ChiTietGhiNhan",
                table: "ChiTietGhiNhan");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CauHinhHeThong",
                table: "CauHinhHeThong");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ButToanGoc",
                table: "ButToanGoc");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ButToanDao",
                table: "ButToanDao");

            migrationBuilder.RenameTable(
                name: "TepDinhKem",
                newName: "TepDinhKems");

            migrationBuilder.RenameTable(
                name: "SoPhatSinh",
                newName: "SoPhatSinhs");

            migrationBuilder.RenameTable(
                name: "PhieuNghiepVu",
                newName: "PhieuNghiepVus");

            migrationBuilder.RenameTable(
                name: "PhieuDieuChinh",
                newName: "PhieuDieuChinhs");

            migrationBuilder.RenameTable(
                name: "PhanCong",
                newName: "PhanCongs");

            migrationBuilder.RenameTable(
                name: "NhatKySuDungAI",
                newName: "NhatKySuDungAIs");

            migrationBuilder.RenameTable(
                name: "NhatKyNgay",
                newName: "NhatKyNgays");

            migrationBuilder.RenameTable(
                name: "NhatKyDangNhap",
                newName: "NhatKyDangNhaps");

            migrationBuilder.RenameTable(
                name: "NguonHoiDapAI",
                newName: "NguonHoiDapAIs");

            migrationBuilder.RenameTable(
                name: "LoNuoiChuong",
                newName: "LoNuoiChuongs");

            migrationBuilder.RenameTable(
                name: "LoNuoi",
                newName: "LoNuois");

            migrationBuilder.RenameTable(
                name: "LichSuXuLy",
                newName: "LichSuXuLys");

            migrationBuilder.RenameTable(
                name: "LichSuHoiDapAI",
                newName: "LichSuHoiDapAIs");

            migrationBuilder.RenameTable(
                name: "KyKhoa",
                newName: "KyKhoas");

            migrationBuilder.RenameTable(
                name: "KhoanChiPhiLo",
                newName: "KhoanChiPhiLos");

            migrationBuilder.RenameTable(
                name: "KeHoachCamTuan",
                newName: "KeHoachCamTuans");

            migrationBuilder.RenameTable(
                name: "KeHoachCam",
                newName: "KeHoachCams");

            migrationBuilder.RenameTable(
                name: "HoSoTaiChinhLo",
                newName: "HoSoTaiChinhLos");

            migrationBuilder.RenameTable(
                name: "DeXuatCamTuan",
                newName: "DeXuatCamTuans");

            migrationBuilder.RenameTable(
                name: "Chuong",
                newName: "Chuongs");

            migrationBuilder.RenameTable(
                name: "ChiTietGhiNhan",
                newName: "ChiTietGhiNhans");

            migrationBuilder.RenameTable(
                name: "CauHinhHeThong",
                newName: "CauHinhHeThongs");

            migrationBuilder.RenameTable(
                name: "ButToanGoc",
                newName: "ButToanGocs");

            migrationBuilder.RenameTable(
                name: "ButToanDao",
                newName: "ButToanDaos");

            migrationBuilder.RenameColumn(
                name: "LoaiNoiDung",
                table: "TepDinhKems",
                newName: "ContentType");

            migrationBuilder.RenameIndex(
                name: "IX_TepDinhKem_PhieuId",
                table: "TepDinhKems",
                newName: "IX_TepDinhKems_PhieuId");

            migrationBuilder.RenameIndex(
                name: "IX_SoPhatSinh_PhieuCanCuId",
                table: "SoPhatSinhs",
                newName: "IX_SoPhatSinhs_PhieuCanCuId");

            migrationBuilder.RenameColumn(
                name: "PhienBanDong",
                table: "PhieuNghiepVus",
                newName: "RowVersion");

            migrationBuilder.RenameColumn(
                name: "KhoaYeuCau",
                table: "PhieuNghiepVus",
                newName: "RequestKey");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVu_NguoiXacNhanId",
                table: "PhieuNghiepVus",
                newName: "IX_PhieuNghiepVus_NguoiXacNhanId");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVu_NguoiLapId",
                table: "PhieuNghiepVus",
                newName: "IX_PhieuNghiepVus_NguoiLapId");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVu_MaPhieu",
                table: "PhieuNghiepVus",
                newName: "IX_PhieuNghiepVus_MaPhieu");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVu_LoGocId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVus",
                newName: "IX_PhieuNghiepVus_LoGocId_TrangThai_LoaiPhieu");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuNghiepVu_KhoaYeuCau",
                table: "PhieuNghiepVus",
                newName: "IX_PhieuNghiepVus_RequestKey");

            migrationBuilder.RenameIndex(
                name: "IX_PhieuDieuChinh_PhieuGocId",
                table: "PhieuDieuChinhs",
                newName: "IX_PhieuDieuChinhs_PhieuGocId");

            migrationBuilder.RenameIndex(
                name: "IX_PhanCong_NguoiDungId_LoId_TuLuc_DenLuc",
                table: "PhanCongs",
                newName: "IX_PhanCongs_NguoiDungId_LoId_TuLuc_DenLuc");

            migrationBuilder.RenameIndex(
                name: "IX_PhanCong_LoId",
                table: "PhanCongs",
                newName: "IX_PhanCongs_LoId");

            migrationBuilder.RenameColumn(
                name: "TongSoToken",
                table: "NhatKySuDungAIs",
                newName: "TotalTokens");

            migrationBuilder.RenameColumn(
                name: "ThoiDiemUtc",
                table: "NhatKySuDungAIs",
                newName: "OccurredUtc");

            migrationBuilder.RenameColumn(
                name: "SoTokenDauVao",
                table: "NhatKySuDungAIs",
                newName: "InputTokens");

            migrationBuilder.RenameColumn(
                name: "SoTokenDauRa",
                table: "NhatKySuDungAIs",
                newName: "OutputTokens");

            migrationBuilder.RenameColumn(
                name: "NguoiDungId",
                table: "NhatKySuDungAIs",
                newName: "UserId");

            migrationBuilder.RenameColumn(
                name: "MoHinh",
                table: "NhatKySuDungAIs",
                newName: "Model");

            migrationBuilder.RenameColumn(
                name: "MaTrangThai",
                table: "NhatKySuDungAIs",
                newName: "StatusCode");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKySuDungAI_ThoiDiemUtc_Id",
                table: "NhatKySuDungAIs",
                newName: "IX_NhatKySuDungAIs_OccurredUtc_Id");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKySuDungAI_NguoiDungId_ThoiDiemUtc",
                table: "NhatKySuDungAIs",
                newName: "IX_NhatKySuDungAIs_UserId_OccurredUtc");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyNgay_NguoiChotId",
                table: "NhatKyNgays",
                newName: "IX_NhatKyNgays_NguoiChotId");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyNgay_LoId_Ngay",
                table: "NhatKyNgays",
                newName: "IX_NhatKyNgays_LoId_Ngay");

            migrationBuilder.RenameColumn(
                name: "TrinhDuyet",
                table: "NhatKyDangNhaps",
                newName: "Browser");

            migrationBuilder.RenameColumn(
                name: "ThoiDiemUtc",
                table: "NhatKyDangNhaps",
                newName: "OccurredUtc");

            migrationBuilder.RenameColumn(
                name: "ThietBi",
                table: "NhatKyDangNhaps",
                newName: "Device");

            migrationBuilder.RenameColumn(
                name: "NguoiDungId",
                table: "NhatKyDangNhaps",
                newName: "UserId");

            migrationBuilder.RenameColumn(
                name: "KetQua",
                table: "NhatKyDangNhaps",
                newName: "Result");

            migrationBuilder.RenameColumn(
                name: "HeDieuHanh",
                table: "NhatKyDangNhaps",
                newName: "OperatingSystem");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyDangNhap_ThoiDiemUtc_Id",
                table: "NhatKyDangNhaps",
                newName: "IX_NhatKyDangNhaps_OccurredUtc_Id");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyDangNhap_NguoiDungId_KetQua_ThoiDiemUtc",
                table: "NhatKyDangNhaps",
                newName: "IX_NhatKyDangNhaps_UserId_Result_OccurredUtc");

            migrationBuilder.RenameIndex(
                name: "IX_NguonHoiDapAI_LoId_Ngay",
                table: "NguonHoiDapAIs",
                newName: "IX_NguonHoiDapAIs_LoId_Ngay");

            migrationBuilder.RenameIndex(
                name: "IX_LoNuoiChuong_ChuongId",
                table: "LoNuoiChuongs",
                newName: "IX_LoNuoiChuongs_ChuongId");

            migrationBuilder.RenameIndex(
                name: "IX_LoNuoi_MaLo",
                table: "LoNuois",
                newName: "IX_LoNuois_MaLo");

            migrationBuilder.RenameIndex(
                name: "IX_LichSuXuLy_PhieuId_ThoiDiem",
                table: "LichSuXuLys",
                newName: "IX_LichSuXuLys_PhieuId_ThoiDiem");

            migrationBuilder.RenameIndex(
                name: "IX_LichSuXuLy_NguoiDungId",
                table: "LichSuXuLys",
                newName: "IX_LichSuXuLys_NguoiDungId");

            migrationBuilder.RenameIndex(
                name: "IX_LichSuHoiDapAI_NguoiDungId_PhamVi_LoId_KhoaQuyen_Id",
                table: "LichSuHoiDapAIs",
                newName: "IX_LichSuHoiDapAIs_NguoiDungId_PhamVi_LoId_KhoaQuyen_Id");

            migrationBuilder.RenameIndex(
                name: "IX_KyKhoa_NguoiKhoaId",
                table: "KyKhoas",
                newName: "IX_KyKhoas_NguoiKhoaId");

            migrationBuilder.RenameIndex(
                name: "IX_KyKhoa_LoId_Thang",
                table: "KyKhoas",
                newName: "IX_KyKhoas_LoId_Thang");

            migrationBuilder.RenameIndex(
                name: "IX_KhoanChiPhiLo_NguoiTaoId",
                table: "KhoanChiPhiLos",
                newName: "IX_KhoanChiPhiLos_NguoiTaoId");

            migrationBuilder.RenameIndex(
                name: "IX_KhoanChiPhiLo_LoId_LoaiChiPhi_NgayPhatSinh",
                table: "KhoanChiPhiLos",
                newName: "IX_KhoanChiPhiLos_LoId_LoaiChiPhi_NgayPhatSinh");

            migrationBuilder.RenameColumn(
                name: "SoConKhiChiaTuan",
                table: "KeHoachCams",
                newName: "WeekBaselineStock");

            migrationBuilder.RenameColumn(
                name: "PhienBanDong",
                table: "KeHoachCams",
                newName: "RowVersion");

            migrationBuilder.RenameColumn(
                name: "DinhMucKg",
                table: "KeHoachCams",
                newName: "QuotaKg");

            migrationBuilder.RenameIndex(
                name: "IX_KeHoachCam_NguoiPhanChiaId",
                table: "KeHoachCams",
                newName: "IX_KeHoachCams_NguoiPhanChiaId");

            migrationBuilder.RenameIndex(
                name: "IX_KeHoachCam_NguoiCapNhatId",
                table: "KeHoachCams",
                newName: "IX_KeHoachCams_NguoiCapNhatId");

            migrationBuilder.RenameIndex(
                name: "IX_KeHoachCam_LoId_Thang",
                table: "KeHoachCams",
                newName: "IX_KeHoachCams_LoId_Thang");

            migrationBuilder.RenameIndex(
                name: "IX_HoSoTaiChinhLo_NguoiCapNhatId",
                table: "HoSoTaiChinhLos",
                newName: "IX_HoSoTaiChinhLos_NguoiCapNhatId");

            migrationBuilder.RenameIndex(
                name: "IX_HoSoTaiChinhLo_LoId",
                table: "HoSoTaiChinhLos",
                newName: "IX_HoSoTaiChinhLos_LoId");

            migrationBuilder.RenameColumn(
                name: "PhienBanDong",
                table: "DeXuatCamTuans",
                newName: "RowVersion");

            migrationBuilder.RenameIndex(
                name: "IX_DeXuatCamTuan_LoId",
                table: "DeXuatCamTuans",
                newName: "IX_DeXuatCamTuans_LoId");

            migrationBuilder.RenameIndex(
                name: "IX_Chuong_MaChuong",
                table: "Chuongs",
                newName: "IX_Chuongs_MaChuong");

            migrationBuilder.RenameIndex(
                name: "IX_ChiTietGhiNhan_PhieuId_STT",
                table: "ChiTietGhiNhans",
                newName: "IX_ChiTietGhiNhans_PhieuId_STT");

            migrationBuilder.RenameIndex(
                name: "IX_ChiTietGhiNhan_LoaiGhiNhan_PhatSinhLuc_PhieuId",
                table: "ChiTietGhiNhans",
                newName: "IX_ChiTietGhiNhans_LoaiGhiNhan_PhatSinhLuc_PhieuId");

            migrationBuilder.RenameIndex(
                name: "IX_ButToanGoc_ChiTietId",
                table: "ButToanGocs",
                newName: "IX_ButToanGocs_ChiTietId");

            migrationBuilder.RenameIndex(
                name: "IX_ButToanDao_ButToanGocId",
                table: "ButToanDaos",
                newName: "IX_ButToanDaos_ButToanGocId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TepDinhKems",
                table: "TepDinhKems",
                column: "TepId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SoPhatSinhs",
                table: "SoPhatSinhs",
                column: "ButToanId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PhieuNghiepVus",
                table: "PhieuNghiepVus",
                column: "PhieuId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PhieuDieuChinhs",
                table: "PhieuDieuChinhs",
                column: "PhieuId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PhanCongs",
                table: "PhanCongs",
                column: "PhanCongId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKySuDungAIs",
                table: "NhatKySuDungAIs",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKyNgays",
                table: "NhatKyNgays",
                column: "NhatKyId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKyDangNhaps",
                table: "NhatKyDangNhaps",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NguonHoiDapAIs",
                table: "NguonHoiDapAIs",
                columns: new[] { "LichSuId", "ThuTu" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LoNuoiChuongs",
                table: "LoNuoiChuongs",
                columns: new[] { "LoId", "ChuongId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LoNuois",
                table: "LoNuois",
                column: "LoId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LichSuXuLys",
                table: "LichSuXuLys",
                column: "LichSuId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LichSuHoiDapAIs",
                table: "LichSuHoiDapAIs",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_KyKhoas",
                table: "KyKhoas",
                column: "KyId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_KhoanChiPhiLos",
                table: "KhoanChiPhiLos",
                column: "ChiPhiId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_KeHoachCamTuans",
                table: "KeHoachCamTuans",
                columns: new[] { "KeHoachId", "TuanSo" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_KeHoachCams",
                table: "KeHoachCams",
                column: "KeHoachId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_HoSoTaiChinhLos",
                table: "HoSoTaiChinhLos",
                column: "HoSoId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeXuatCamTuans",
                table: "DeXuatCamTuans",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Chuongs",
                table: "Chuongs",
                column: "ChuongId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ChiTietGhiNhans",
                table: "ChiTietGhiNhans",
                column: "ChiTietId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CauHinhHeThongs",
                table: "CauHinhHeThongs",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ButToanGocs",
                table: "ButToanGocs",
                column: "ButToanId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ButToanDaos",
                table: "ButToanDaos",
                column: "ButToanId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_KeHoachCam_QuotaDuong",
                table: "KeHoachCams",
                sql: "[QuotaKg] >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanDaos_ButToanGocs_ButToanGocId",
                table: "ButToanDaos",
                column: "ButToanGocId",
                principalTable: "ButToanGocs",
                principalColumn: "ButToanId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanDaos_SoPhatSinhs_ButToanId",
                table: "ButToanDaos",
                column: "ButToanId",
                principalTable: "SoPhatSinhs",
                principalColumn: "ButToanId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanGocs_ChiTietGhiNhans_ChiTietId",
                table: "ButToanGocs",
                column: "ChiTietId",
                principalTable: "ChiTietGhiNhans",
                principalColumn: "ChiTietId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ButToanGocs_SoPhatSinhs_ButToanId",
                table: "ButToanGocs",
                column: "ButToanId",
                principalTable: "SoPhatSinhs",
                principalColumn: "ButToanId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ChiTietGhiNhans_PhieuNghiepVus_PhieuId",
                table: "ChiTietGhiNhans",
                column: "PhieuId",
                principalTable: "PhieuNghiepVus",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DeXuatCamTuans_LoNuois_LoId",
                table: "DeXuatCamTuans",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_HoSoTaiChinhLos_AspNetUsers_NguoiCapNhatId",
                table: "HoSoTaiChinhLos",
                column: "NguoiCapNhatId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HoSoTaiChinhLos_LoNuois_LoId",
                table: "HoSoTaiChinhLos",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiCapNhatId",
                table: "KeHoachCams",
                column: "NguoiCapNhatId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiPhanChiaId",
                table: "KeHoachCams",
                column: "NguoiPhanChiaId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCams_LoNuois_LoId",
                table: "KeHoachCams",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCamTuans_KeHoachCams_KeHoachId",
                table: "KeHoachCamTuans",
                column: "KeHoachId",
                principalTable: "KeHoachCams",
                principalColumn: "KeHoachId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_KhoanChiPhiLos_AspNetUsers_NguoiTaoId",
                table: "KhoanChiPhiLos",
                column: "NguoiTaoId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KhoanChiPhiLos_LoNuois_LoId",
                table: "KhoanChiPhiLos",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KyKhoas_AspNetUsers_NguoiKhoaId",
                table: "KyKhoas",
                column: "NguoiKhoaId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KyKhoas_LoNuois_LoId",
                table: "KyKhoas",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuHoiDapAIs_AspNetUsers_NguoiDungId",
                table: "LichSuHoiDapAIs",
                column: "NguoiDungId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuXuLys_AspNetUsers_NguoiDungId",
                table: "LichSuXuLys",
                column: "NguoiDungId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuXuLys_PhieuNghiepVus_PhieuId",
                table: "LichSuXuLys",
                column: "PhieuId",
                principalTable: "PhieuNghiepVus",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_LoNuoiChuongs_Chuongs_ChuongId",
                table: "LoNuoiChuongs",
                column: "ChuongId",
                principalTable: "Chuongs",
                principalColumn: "ChuongId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LoNuoiChuongs_LoNuois_LoId",
                table: "LoNuoiChuongs",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_NguonHoiDapAIs_LichSuHoiDapAIs_LichSuId",
                table: "NguonHoiDapAIs",
                column: "LichSuId",
                principalTable: "LichSuHoiDapAIs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_NhatKyNgays_AspNetUsers_NguoiChotId",
                table: "NhatKyNgays",
                column: "NguoiChotId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_NhatKyNgays_LoNuois_LoId",
                table: "NhatKyNgays",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhanCongs_AspNetUsers_NguoiDungId",
                table: "PhanCongs",
                column: "NguoiDungId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhanCongs_LoNuois_LoId",
                table: "PhanCongs",
                column: "LoId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuDieuChinhs_PhieuNghiepVus_PhieuGocId",
                table: "PhieuDieuChinhs",
                column: "PhieuGocId",
                principalTable: "PhieuNghiepVus",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuDieuChinhs_PhieuNghiepVus_PhieuId",
                table: "PhieuDieuChinhs",
                column: "PhieuId",
                principalTable: "PhieuNghiepVus",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVus_AspNetUsers_NguoiLapId",
                table: "PhieuNghiepVus",
                column: "NguoiLapId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVus_AspNetUsers_NguoiXacNhanId",
                table: "PhieuNghiepVus",
                column: "NguoiXacNhanId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVus_LoNuois_LoGocId",
                table: "PhieuNghiepVus",
                column: "LoGocId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SoPhatSinhs_PhieuNghiepVus_PhieuCanCuId",
                table: "SoPhatSinhs",
                column: "PhieuCanCuId",
                principalTable: "PhieuNghiepVus",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TepDinhKems_PhieuNghiepVus_PhieuId",
                table: "TepDinhKems",
                column: "PhieuId",
                principalTable: "PhieuNghiepVus",
                principalColumn: "PhieuId",
                onDelete: ReferentialAction.Cascade);
            CapNhatLienKet(migrationBuilder, "PhieuNghiepVus", "PhieuDieuChinhs");
        }

        // SQL Server does not rewrite module definitions when renaming a table.
        private static void CapNhatLienKet(MigrationBuilder migrationBuilder, string phieu, string dieuChinh)
        {
            // NormalizeCorrectionLot replaced LoId with a virtual column (no FK or index).
            // Release its dependency on the function before changing the SQL module.
            migrationBuilder.DropColumn(name: "LoId", table: phieu);
            migrationBuilder.Sql($"""
                ALTER FUNCTION dbo.LoCuaPhieuGoc(@PhieuId bigint)
                RETURNS bigint
                AS
                BEGIN
                    DECLARE @LoId bigint, @PhieuTiepTheo bigint;
                    WHILE @PhieuId IS NOT NULL
                    BEGIN
                        SET @PhieuTiepTheo = NULL;
                        SELECT @LoId = p.LoGocId, @PhieuTiepTheo = d.PhieuGocId
                        FROM dbo.{phieu} AS p
                        LEFT JOIN dbo.{dieuChinh} AS d ON d.PhieuId = p.PhieuId
                        WHERE p.PhieuId = @PhieuId;
                        IF @LoId IS NOT NULL RETURN @LoId;
                        SET @PhieuId = @PhieuTiepTheo;
                    END;
                    RETURN NULL;
                END;
                """);
            migrationBuilder.Sql($"""
                ALTER TRIGGER dbo.TR_PhieuDieuChinhs_BaoVeLienKet
                ON dbo.{dieuChinh} AFTER INSERT, UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (
                        SELECT 1 FROM deleted AS d
                        JOIN dbo.{phieu} AS p ON p.PhieuId = d.PhieuId)
                        THROW 51010, N'Liên kết phiếu gốc đã ghi không được sửa hoặc xóa.', 1;

                    IF EXISTS (
                        SELECT 1 FROM inserted AS i
                        JOIN dbo.{phieu} AS p ON p.PhieuId = i.PhieuId
                        WHERE p.LoGocId IS NOT NULL OR dbo.LoCuaPhieuGoc(i.PhieuGocId) IS NULL)
                        THROW 51011, N'Liên kết điều chỉnh phải trỏ tới chuỗi phiếu có lô hợp lệ.', 1;
                END;
                """);
            migrationBuilder.AddColumn<long>(name: "LoId", table: phieu, type: "bigint",
                computedColumnSql: "COALESCE([LoGocId], [dbo].[LoCuaPhieuGoc]([PhieuId]))", stored: false);
        }
    }
}
