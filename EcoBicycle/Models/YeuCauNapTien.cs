using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class YeuCauNapTien
    {
        [Key]
        [Column("id_yeu_cau_nap_tien", TypeName = "varchar(36)")]
        public string IdYeuCauNapTien { get; set; } = null!;

        [Required]
        [Column("id_tai_khoan", TypeName = "varchar(36)")]
        public string IdTaiKhoan { get; set; } = null!;

        [Required]
        [Column("so_tien", TypeName = "decimal(15,0)")]
        public decimal SoTien { get; set; }

        [Required]
        [StringLength(40)]
        [Column("ma_chuyen_khoan", TypeName = "varchar(40)")]
        public string MaChuyenKhoan { get; set; } = null!;

        [StringLength(100)]
        [Column("ma_giao_dich_khach_hang", TypeName = "varchar(100)")]
        public string? MaGiaoDichKhachHang { get; set; }

        [StringLength(64)]
        [Column("ten_tep_bien_lai", TypeName = "varchar(64)")]
        public string? TenTepBienLai { get; set; }

        [Required]
        [StringLength(20)]
        [Column("trang_thai", TypeName = "varchar(20)")]
        public string TrangThai { get; set; } = "PENDING";

        [Required]
        [Column("ngay_tao", TypeName = "datetime")]
        public DateTime NgayTao { get; set; }

        [Column("id_admin_xu_ly", TypeName = "varchar(36)")]
        public string? IdAdminXuLy { get; set; }

        [Column("ngay_xu_ly", TypeName = "datetime")]
        public DateTime? NgayXuLy { get; set; }

        [StringLength(100)]
        [Column("ma_giao_dich_xac_nhan", TypeName = "varchar(100)")]
        public string? MaGiaoDichXacNhan { get; set; }

        [StringLength(500)]
        [Column("ly_do_tu_choi", TypeName = "nvarchar(500)")]
        public string? LyDoTuChoi { get; set; }

        [Column("id_giao_dich_vi", TypeName = "varchar(36)")]
        public string? IdGiaoDichVi { get; set; }

        public TaiKhoan KhachHang { get; set; } = null!;
        public TaiKhoan? AdminXuLy { get; set; }
        public GiaoDichVi? GiaoDichVi { get; set; }
    }
}
