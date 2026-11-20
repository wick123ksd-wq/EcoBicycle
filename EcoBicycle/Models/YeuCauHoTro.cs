using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class YeuCauHoTro
    {
        [Key]
        [Column("id_yeu_cau")]
        public string IdYeuCau { get; set; } = null!;

        [Required]
        [Column("id_khach_hang")]
        public string IdKhachHang { get; set; } = null!;

        [Column("id_nhan_vien")]
        public string? IdNhanVien { get; set; } // nullable

        [Column("id_phieu_thue")]
        public string? IdPhieuThue { get; set; } // nullable

        [Required]
        [Column("chu_de")]
        public string ChuDe { get; set; } = null!;

        [Required]
        [Column("noi_dung")]
        public string NoiDung { get; set; } = null!;

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("thoi_gian_tao")]
        public DateTime ThoiGianTao { get; set; }

        [Column("thoi_gian_giai_quyet")]
        public DateTime? ThoiGianGiaiQuyet { get; set; } // nullable

        // Navigation properties
        public TaiKhoan KhachHang { get; set; } = null!;
        public TaiKhoan? NhanVien { get; set; }
        public PhieuThue? PhieuThue { get; set; }
    }
}
