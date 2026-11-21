using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EcoBicycle.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CHINH_SACH_GIA_THUE",
                columns: table => new
                {
                    id_chinh_sach = table.Column<string>(type: "varchar(36)", nullable: false),
                    don_gia_gio = table.Column<decimal>(type: "decimal(15,0)", nullable: false),
                    ngay_bat_dau = table.Column<DateTime>(type: "datetime", nullable: false),
                    ngay_ket_thuc = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CHINH_SACH_GIA_THUE", x => x.id_chinh_sach);
                });

            migrationBuilder.CreateTable(
                name: "TAI_KHOAN",
                columns: table => new
                {
                    id_tai_khoan = table.Column<string>(type: "varchar(36)", nullable: false),
                    ho_ten = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    email = table.Column<string>(type: "varchar(255)", nullable: false),
                    mat_khau_ma_hoa = table.Column<string>(type: "varchar(255)", nullable: false),
                    so_dien_thoai = table.Column<string>(type: "varchar(20)", nullable: true),
                    vai_tro = table.Column<string>(type: "varchar(20)", nullable: false),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false),
                    ngay_tao = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TAI_KHOAN", x => x.id_tai_khoan);
                });

            migrationBuilder.CreateTable(
                name: "TRAM_XE",
                columns: table => new
                {
                    id_tram = table.Column<string>(type: "varchar(36)", nullable: false),
                    ten_tram = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    dia_chi = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    suc_chua = table.Column<int>(type: "int", nullable: false),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRAM_XE", x => x.id_tram);
                    table.CheckConstraint("CK_TRAM_XE_SUC_CHUA_NONNEGATIVE", "[suc_chua] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "VI_DIEN_TU",
                columns: table => new
                {
                    id_vi = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_tai_khoan = table.Column<string>(type: "varchar(36)", nullable: false),
                    so_du_kha_dung = table.Column<decimal>(type: "decimal(15,0)", nullable: false, defaultValue: 0m),
                    ngay_cap_nhat = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VI_DIEN_TU", x => x.id_vi);
                    table.ForeignKey(
                        name: "FK_VI_DIEN_TU_TAI_KHOAN_id_tai_khoan",
                        column: x => x.id_tai_khoan,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                });

            migrationBuilder.CreateTable(
                name: "XE_DAP",
                columns: table => new
                {
                    id_xe = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_tram = table.Column<string>(type: "varchar(36)", nullable: false),
                    ma_qr = table.Column<string>(type: "varchar(255)", nullable: false),
                    ten_xe = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_XE_DAP", x => x.id_xe);
                    table.ForeignKey(
                        name: "FK_XE_DAP_TRAM_XE_id_tram",
                        column: x => x.id_tram,
                        principalTable: "TRAM_XE",
                        principalColumn: "id_tram");
                });

            migrationBuilder.CreateTable(
                name: "PHIEU_THUE",
                columns: table => new
                {
                    id_phieu_thue = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_tai_khoan = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_xe = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_chinh_sach = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_tram_nhan = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_tram_tra = table.Column<string>(type: "varchar(36)", nullable: true),
                    thoi_gian_bat_dau = table.Column<DateTime>(type: "datetime", nullable: false),
                    thoi_gian_ket_thuc = table.Column<DateTime>(type: "datetime", nullable: true),
                    don_gia_ap_dung = table.Column<decimal>(type: "decimal(15,0)", nullable: false),
                    chi_phi_thue_thuc_te = table.Column<decimal>(type: "decimal(15,0)", nullable: true),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PHIEU_THUE", x => x.id_phieu_thue);
                    table.ForeignKey(
                        name: "FK_PHIEU_THUE_CHINH_SACH_GIA_THUE_id_chinh_sach",
                        column: x => x.id_chinh_sach,
                        principalTable: "CHINH_SACH_GIA_THUE",
                        principalColumn: "id_chinh_sach");
                    table.ForeignKey(
                        name: "FK_PHIEU_THUE_TAI_KHOAN_id_tai_khoan",
                        column: x => x.id_tai_khoan,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                    table.ForeignKey(
                        name: "FK_PHIEU_THUE_TRAM_XE_id_tram_nhan",
                        column: x => x.id_tram_nhan,
                        principalTable: "TRAM_XE",
                        principalColumn: "id_tram");
                    table.ForeignKey(
                        name: "FK_PHIEU_THUE_TRAM_XE_id_tram_tra",
                        column: x => x.id_tram_tra,
                        principalTable: "TRAM_XE",
                        principalColumn: "id_tram");
                    table.ForeignKey(
                        name: "FK_PHIEU_THUE_XE_DAP_id_xe",
                        column: x => x.id_xe,
                        principalTable: "XE_DAP",
                        principalColumn: "id_xe");
                });

            migrationBuilder.CreateTable(
                name: "GIAO_DICH_VI",
                columns: table => new
                {
                    id_giao_dich = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_vi = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_phieu_thue = table.Column<string>(type: "varchar(36)", nullable: true),
                    so_tien = table.Column<decimal>(type: "decimal(15,0)", nullable: false),
                    loai_giao_dich = table.Column<string>(type: "varchar(30)", nullable: false),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false),
                    thoi_gian_tao = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GIAO_DICH_VI", x => x.id_giao_dich);
                    table.ForeignKey(
                        name: "FK_GIAO_DICH_VI_PHIEU_THUE_id_phieu_thue",
                        column: x => x.id_phieu_thue,
                        principalTable: "PHIEU_THUE",
                        principalColumn: "id_phieu_thue");
                    table.ForeignKey(
                        name: "FK_GIAO_DICH_VI_VI_DIEN_TU_id_vi",
                        column: x => x.id_vi,
                        principalTable: "VI_DIEN_TU",
                        principalColumn: "id_vi");
                });

            migrationBuilder.CreateTable(
                name: "KHOAN_NO",
                columns: table => new
                {
                    id_khoan_no = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_tai_khoan = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_phieu_thue = table.Column<string>(type: "varchar(36)", nullable: false),
                    so_tien_ban_dau = table.Column<decimal>(type: "decimal(15,0)", nullable: false),
                    so_tien_con_lai = table.Column<decimal>(type: "decimal(15,0)", nullable: false),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false),
                    ngay_tao = table.Column<DateTime>(type: "datetime", nullable: false),
                    ngay_thanh_toan = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KHOAN_NO", x => x.id_khoan_no);
                    table.CheckConstraint("CK_KHOAN_NO_SO_TIEN_BAN_DAU_POSITIVE", "[so_tien_ban_dau] > 0");
                    table.CheckConstraint("CK_KHOAN_NO_SO_TIEN_CON_LAI_RANGE", "[so_tien_con_lai] >= 0 AND [so_tien_con_lai] <= [so_tien_ban_dau]");
                    table.ForeignKey(
                        name: "FK_KHOAN_NO_PHIEU_THUE_id_phieu_thue",
                        column: x => x.id_phieu_thue,
                        principalTable: "PHIEU_THUE",
                        principalColumn: "id_phieu_thue");
                    table.ForeignKey(
                        name: "FK_KHOAN_NO_TAI_KHOAN_id_tai_khoan",
                        column: x => x.id_tai_khoan,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                });

            migrationBuilder.CreateTable(
                name: "SU_CO",
                columns: table => new
                {
                    id_su_co = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_xe = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_phieu_thue = table.Column<string>(type: "varchar(36)", nullable: true),
                    id_nhan_vien_ghi_nhan = table.Column<string>(type: "varchar(36)", nullable: false),
                    loai_su_co = table.Column<string>(type: "varchar(50)", nullable: false),
                    mo_ta = table.Column<string>(type: "nvarchar(1000)", nullable: false),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false),
                    thoi_gian_tao = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SU_CO", x => x.id_su_co);
                    table.ForeignKey(
                        name: "FK_SU_CO_PHIEU_THUE_id_phieu_thue",
                        column: x => x.id_phieu_thue,
                        principalTable: "PHIEU_THUE",
                        principalColumn: "id_phieu_thue");
                    table.ForeignKey(
                        name: "FK_SU_CO_TAI_KHOAN_id_nhan_vien_ghi_nhan",
                        column: x => x.id_nhan_vien_ghi_nhan,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                    table.ForeignKey(
                        name: "FK_SU_CO_XE_DAP_id_xe",
                        column: x => x.id_xe,
                        principalTable: "XE_DAP",
                        principalColumn: "id_xe");
                });

            migrationBuilder.CreateTable(
                name: "YEU_CAU_HO_TRO",
                columns: table => new
                {
                    id_yeu_cau = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_khach_hang = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_nhan_vien_xu_ly = table.Column<string>(type: "varchar(36)", nullable: true),
                    id_phieu_thue = table.Column<string>(type: "varchar(36)", nullable: true),
                    chu_de = table.Column<string>(type: "nvarchar(200)", nullable: false),
                    noi_dung = table.Column<string>(type: "nvarchar(1000)", nullable: false),
                    trang_thai = table.Column<string>(type: "varchar(20)", nullable: false),
                    thoi_gian_tao = table.Column<DateTime>(type: "datetime", nullable: false),
                    thoi_gian_giai_quyet = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YEU_CAU_HO_TRO", x => x.id_yeu_cau);
                    table.ForeignKey(
                        name: "FK_YEU_CAU_HO_TRO_PHIEU_THUE_id_phieu_thue",
                        column: x => x.id_phieu_thue,
                        principalTable: "PHIEU_THUE",
                        principalColumn: "id_phieu_thue");
                    table.ForeignKey(
                        name: "FK_YEU_CAU_HO_TRO_TAI_KHOAN_id_khach_hang",
                        column: x => x.id_khach_hang,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                    table.ForeignKey(
                        name: "FK_YEU_CAU_HO_TRO_TAI_KHOAN_id_nhan_vien_xu_ly",
                        column: x => x.id_nhan_vien_xu_ly,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                });

            migrationBuilder.CreateTable(
                name: "YEU_CAU_TRA_TAM_THOI",
                columns: table => new
                {
                    id_yeu_cau_tra = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_phieu_thue = table.Column<string>(type: "varchar(36)", nullable: true),
                    id_khach_hang = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_nhan_vien_xac_nhan = table.Column<string>(type: "varchar(36)", nullable: true),
                    dia_diem_de_xuat = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    trang_thai_xac_nhan = table.Column<string>(type: "varchar(20)", nullable: false),
                    thoi_gian_yeu_cau = table.Column<DateTime>(type: "datetime", nullable: false),
                    thoi_gian_xac_nhan = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YEU_CAU_TRA_TAM_THOI", x => x.id_yeu_cau_tra);
                    table.ForeignKey(
                        name: "FK_YEU_CAU_TRA_TAM_THOI_PHIEU_THUE_id_phieu_thue",
                        column: x => x.id_phieu_thue,
                        principalTable: "PHIEU_THUE",
                        principalColumn: "id_phieu_thue");
                    table.ForeignKey(
                        name: "FK_YEU_CAU_TRA_TAM_THOI_TAI_KHOAN_id_khach_hang",
                        column: x => x.id_khach_hang,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                    table.ForeignKey(
                        name: "FK_YEU_CAU_TRA_TAM_THOI_TAI_KHOAN_id_nhan_vien_xac_nhan",
                        column: x => x.id_nhan_vien_xac_nhan,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                });

            migrationBuilder.CreateTable(
                name: "THANH_TOAN_NO",
                columns: table => new
                {
                    id_thanh_toan_no = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_khoan_no = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_giao_dich = table.Column<string>(type: "varchar(36)", nullable: false),
                    so_tien = table.Column<decimal>(type: "decimal(15,0)", nullable: false),
                    thoi_gian_thanh_toan = table.Column<DateTime>(type: "datetime", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_THANH_TOAN_NO", x => x.id_thanh_toan_no);
                    table.CheckConstraint("CK_THANH_TOAN_NO_SO_TIEN_POSITIVE", "[so_tien] > 0");
                    table.ForeignKey(
                        name: "FK_THANH_TOAN_NO_GIAO_DICH_VI_id_giao_dich",
                        column: x => x.id_giao_dich,
                        principalTable: "GIAO_DICH_VI",
                        principalColumn: "id_giao_dich");
                    table.ForeignKey(
                        name: "FK_THANH_TOAN_NO_KHOAN_NO_id_khoan_no",
                        column: x => x.id_khoan_no,
                        principalTable: "KHOAN_NO",
                        principalColumn: "id_khoan_no");
                });

            migrationBuilder.CreateIndex(
                name: "IX_GIAO_DICH_VI_id_phieu_thue",
                table: "GIAO_DICH_VI",
                column: "id_phieu_thue");

            migrationBuilder.CreateIndex(
                name: "IX_GIAO_DICH_VI_id_vi",
                table: "GIAO_DICH_VI",
                column: "id_vi");

            migrationBuilder.CreateIndex(
                name: "IX_KHOAN_NO_id_phieu_thue",
                table: "KHOAN_NO",
                column: "id_phieu_thue",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KHOAN_NO_id_tai_khoan",
                table: "KHOAN_NO",
                column: "id_tai_khoan");

            migrationBuilder.CreateIndex(
                name: "IX_PHIEU_THUE_id_chinh_sach",
                table: "PHIEU_THUE",
                column: "id_chinh_sach");

            migrationBuilder.CreateIndex(
                name: "IX_PHIEU_THUE_id_tai_khoan",
                table: "PHIEU_THUE",
                column: "id_tai_khoan");

            migrationBuilder.CreateIndex(
                name: "IX_PHIEU_THUE_id_tram_nhan",
                table: "PHIEU_THUE",
                column: "id_tram_nhan");

            migrationBuilder.CreateIndex(
                name: "IX_PHIEU_THUE_id_tram_tra",
                table: "PHIEU_THUE",
                column: "id_tram_tra");

            migrationBuilder.CreateIndex(
                name: "IX_PHIEU_THUE_id_xe",
                table: "PHIEU_THUE",
                column: "id_xe");

            migrationBuilder.CreateIndex(
                name: "IX_SU_CO_id_nhan_vien_ghi_nhan",
                table: "SU_CO",
                column: "id_nhan_vien_ghi_nhan");

            migrationBuilder.CreateIndex(
                name: "IX_SU_CO_id_phieu_thue",
                table: "SU_CO",
                column: "id_phieu_thue");

            migrationBuilder.CreateIndex(
                name: "IX_SU_CO_id_xe",
                table: "SU_CO",
                column: "id_xe");

            migrationBuilder.CreateIndex(
                name: "IX_TAI_KHOAN_email",
                table: "TAI_KHOAN",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_THANH_TOAN_NO_id_giao_dich",
                table: "THANH_TOAN_NO",
                column: "id_giao_dich",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_THANH_TOAN_NO_id_khoan_no",
                table: "THANH_TOAN_NO",
                column: "id_khoan_no");

            migrationBuilder.CreateIndex(
                name: "IX_VI_DIEN_TU_id_tai_khoan",
                table: "VI_DIEN_TU",
                column: "id_tai_khoan",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_XE_DAP_id_tram",
                table: "XE_DAP",
                column: "id_tram");

            migrationBuilder.CreateIndex(
                name: "IX_XE_DAP_ma_qr",
                table: "XE_DAP",
                column: "ma_qr",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_HO_TRO_id_khach_hang",
                table: "YEU_CAU_HO_TRO",
                column: "id_khach_hang");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_HO_TRO_id_nhan_vien_xu_ly",
                table: "YEU_CAU_HO_TRO",
                column: "id_nhan_vien_xu_ly");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_HO_TRO_id_phieu_thue",
                table: "YEU_CAU_HO_TRO",
                column: "id_phieu_thue");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_TRA_TAM_THOI_id_khach_hang",
                table: "YEU_CAU_TRA_TAM_THOI",
                column: "id_khach_hang");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_TRA_TAM_THOI_id_nhan_vien_xac_nhan",
                table: "YEU_CAU_TRA_TAM_THOI",
                column: "id_nhan_vien_xac_nhan");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_TRA_TAM_THOI_id_phieu_thue",
                table: "YEU_CAU_TRA_TAM_THOI",
                column: "id_phieu_thue");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SU_CO");

            migrationBuilder.DropTable(
                name: "THANH_TOAN_NO");

            migrationBuilder.DropTable(
                name: "YEU_CAU_HO_TRO");

            migrationBuilder.DropTable(
                name: "YEU_CAU_TRA_TAM_THOI");

            migrationBuilder.DropTable(
                name: "GIAO_DICH_VI");

            migrationBuilder.DropTable(
                name: "KHOAN_NO");

            migrationBuilder.DropTable(
                name: "VI_DIEN_TU");

            migrationBuilder.DropTable(
                name: "PHIEU_THUE");

            migrationBuilder.DropTable(
                name: "CHINH_SACH_GIA_THUE");

            migrationBuilder.DropTable(
                name: "TAI_KHOAN");

            migrationBuilder.DropTable(
                name: "XE_DAP");

            migrationBuilder.DropTable(
                name: "TRAM_XE");
        }
    }
}
