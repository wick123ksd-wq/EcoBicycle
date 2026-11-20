using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class YeuCauTraTamThoi
    {
        [Key]
        [Column("id_yeu_cau_tra")]
        public string IdYeuCauTra { get; set; } = null!;

        [Required]
        [Column("id_phieu_thue")]
        public string IdPhieuThue { get; set; } = null!;

        [Required]
        [Column("id_khach_hang")]
        public string IdKhachHang { get; set; } = null!;

        [Column("id_nhan_vien_xac_nhan")]
        public string? IdNhanVienXacNhan { get; set; } // nullable

        [Required]
        [Column("dia_diem_de_xuat")]
        public string DiaDiemDeXuat { get; set; } = null!;

        [Required]
        [Column("trang_thai_xac_nhan")]
        public string TrangThaiXacNhan { get; set; } = null!;

        [Required]
        [Column("thoi_gian_yeu_cau")]
        public DateTime ThoiGianYeuCau { get; set; }

        [Column("thoi_gian_xac_nhan")]
        public DateTime? ThoiGianXacNhan { get; set; } // nullable

        // Navigation properties
        public PhieuThue PhieuThue { get; set; } = null!;
        public TaiKhoan KhachHang { get; set; } = null!;
        public TaiKhoan? NhanVienXacNhan { get; set; }
    }
}
