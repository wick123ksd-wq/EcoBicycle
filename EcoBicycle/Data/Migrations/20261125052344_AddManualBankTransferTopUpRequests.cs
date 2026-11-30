using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EcoBicycle.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddManualBankTransferTopUpRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "YEU_CAU_NAP_TIEN",
                columns: table => new
                {
                    id_yeu_cau_nap_tien = table.Column<string>(type: "varchar(36)", nullable: false),
                    id_tai_khoan = table.Column<string>(type: "varchar(36)", nullable: false),
                    so_tien = table.Column<decimal>(type: "decimal(15,0)", nullable: false),
                    ma_chuyen_khoan = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    ma_giao_dich_khach_hang = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    ten_tep_bien_lai = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true),
                    trang_thai = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    ngay_tao = table.Column<DateTime>(type: "datetime", nullable: false),
                    id_admin_xu_ly = table.Column<string>(type: "varchar(36)", nullable: true),
                    ngay_xu_ly = table.Column<DateTime>(type: "datetime", nullable: true),
                    ma_giao_dich_xac_nhan = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    ly_do_tu_choi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    id_giao_dich_vi = table.Column<string>(type: "varchar(36)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YEU_CAU_NAP_TIEN", x => x.id_yeu_cau_nap_tien);
                    table.CheckConstraint("CK_YEU_CAU_NAP_TIEN_AMOUNT_POSITIVE", "[so_tien] > 0");
                    table.ForeignKey(
                        name: "FK_YEU_CAU_NAP_TIEN_GIAO_DICH_VI_id_giao_dich_vi",
                        column: x => x.id_giao_dich_vi,
                        principalTable: "GIAO_DICH_VI",
                        principalColumn: "id_giao_dich");
                    table.ForeignKey(
                        name: "FK_YEU_CAU_NAP_TIEN_TAI_KHOAN_id_admin_xu_ly",
                        column: x => x.id_admin_xu_ly,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                    table.ForeignKey(
                        name: "FK_YEU_CAU_NAP_TIEN_TAI_KHOAN_id_tai_khoan",
                        column: x => x.id_tai_khoan,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "id_tai_khoan");
                });

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_NAP_TIEN_id_admin_xu_ly",
                table: "YEU_CAU_NAP_TIEN",
                column: "id_admin_xu_ly");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_NAP_TIEN_id_giao_dich_vi",
                table: "YEU_CAU_NAP_TIEN",
                column: "id_giao_dich_vi",
                unique: true,
                filter: "[id_giao_dich_vi] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_NAP_TIEN_id_tai_khoan",
                table: "YEU_CAU_NAP_TIEN",
                column: "id_tai_khoan");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_NAP_TIEN_ma_chuyen_khoan",
                table: "YEU_CAU_NAP_TIEN",
                column: "ma_chuyen_khoan",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YEU_CAU_NAP_TIEN_ma_giao_dich_xac_nhan",
                table: "YEU_CAU_NAP_TIEN",
                column: "ma_giao_dich_xac_nhan",
                unique: true,
                filter: "[ma_giao_dich_xac_nhan] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "YEU_CAU_NAP_TIEN");
        }
    }
}
