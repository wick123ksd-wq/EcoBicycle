using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class YeuCauHoTro
    {
        [Key]
        [Column("id_yeu_cau", TypeName = "varchar(36)")]
        public string IdYeuCau { get; set; } = null!;

        [Required]
        [Column("id_khach_hang", TypeName = "varchar(36)")]
        public string IdKhachHang { get; set; } = null!;

        [Column("id_nhan_vien_xu_ly", TypeName = "varchar(36)")]
        public string? IdNhanVienXuLy { get; set; }

        [Column("id_phieu_thue", TypeName = "varchar(36)")]
        public string? IdPhieuThue { get; set; } // nullable

        [Required]
        [Column("chu_de", TypeName = "nvarchar(200)")]
        public string ChuDe { get; set; } = null!;

        [Required]
        [Column("noi_dung", TypeName = "nvarchar(1000)")]
        public string NoiDung { get; set; } = null!;

        [Required]
        [Column("trang_thai", TypeName = "varchar(20)")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("thoi_gian_tao", TypeName = "datetime")]
        public DateTime ThoiGianTao { get; set; }

        [Column("thoi_gian_giai_quyet", TypeName = "datetime")]
        public DateTime? ThoiGianGiaiQuyet { get; set; } // nullable

        // Navigation properties
        public TaiKhoan KhachHang { get; set; } = null!;
        public TaiKhoan? NhanVien { get; set; }
        public PhieuThue? PhieuThue { get; set; }
    }
}
