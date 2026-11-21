using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class YeuCauTraTamThoi
    {
        [Key]
        [Column("id_yeu_cau_tra", TypeName = "varchar(36)")]
        public string IdYeuCauTra { get; set; } = null!;

        [Column("id_phieu_thue", TypeName = "varchar(36)")]
        public string? IdPhieuThue { get; set; }

        [Required]
        [Column("id_khach_hang", TypeName = "varchar(36)")]
        public string IdKhachHang { get; set; } = null!;

        [Column("id_nhan_vien_xac_nhan", TypeName = "varchar(36)")]
        public string? IdNhanVienXacNhan { get; set; } // nullable

        [Required]
        [Column("dia_diem_de_xuat", TypeName = "nvarchar(255)")]
        public string DiaDiemDeXuat { get; set; } = null!;

        [Required]
        [Column("trang_thai_xac_nhan", TypeName = "varchar(20)")]
        public string TrangThaiXacNhan { get; set; } = null!;

        [Required]
        [Column("thoi_gian_yeu_cau", TypeName = "datetime")]
        public DateTime ThoiGianYeuCau { get; set; }

        [Column("thoi_gian_xac_nhan", TypeName = "datetime")]
        public DateTime? ThoiGianXacNhan { get; set; } // nullable

        // Navigation properties
        public PhieuThue? PhieuThue { get; set; }
        public TaiKhoan KhachHang { get; set; } = null!;
        public TaiKhoan? NhanVienXacNhan { get; set; }
    }
}
