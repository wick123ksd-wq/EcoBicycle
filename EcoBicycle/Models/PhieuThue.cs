using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class PhieuThue
    {
        [Key]
        [Column("id_phieu_thue")]
        public string IdPhieuThue { get; set; } = null!;

        [Required]
        [Column("id_tai_khoan")]
        public string IdTaiKhoan { get; set; } = null!;

        [Required]
        [Column("id_xe")]
        public string IdXe { get; set; } = null!;

        [Column("id_chinh_sach")]
        public string IdChinhSach { get; set; } = null!;

        // Id of the station where bike is taken (required)
        [Column("id_tram_nhan")]
        public string IdTramNhan { get; set; } = null!;

        [Column("id_tram_tra")]
        public string? IdTramTra { get; set; } // nullable

        [Required]
        [Column("thoi_gian_bat_dau")]
        public DateTime ThoiGianBatDau { get; set; }

        [Column("thoi_gian_ket_thuc")]
        public DateTime? ThoiGianKetThuc { get; set; } // nullable

        // Alias properties for compatibility with tests
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public DateTime NgayThue { get => ThoiGianBatDau; set => ThoiGianBatDau = value; }

        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public DateTime? NgayTra { get => ThoiGianKetThuc; set => ThoiGianKetThuc = value; }

        [Required]
        [Column("don_gia_ap_dung", TypeName = "decimal(15,0)")]
        public decimal DonGiaApDung { get; set; }

        [Column("chi_phi_thuc_te", TypeName = "decimal(15,0)")]
        public decimal? ChiPhiThucTe { get; set; } // nullable

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        // Navigation properties
        public TaiKhoan TaiKhoan { get; set; } = null!;
        public XeDap XeDap { get; set; } = null!;
        public ChinhSachGiaThue ChinhSachGiaThue { get; set; } = null!;
        public TramXe TramNhan { get; set; } = null!;
        public TramXe? TramTra { get; set; }
        public ICollection<GiaoDichVi> GiaoDichVis { get; set; } = new List<GiaoDichVi>();
        public KhoanNo? KhoanNo { get; set; }
        public ICollection<YeuCauHoTro> YeuCauHoTroKhachHang { get; set; } = new List<YeuCauHoTro>();
        public ICollection<YeuCauTraTamThoi> YeuCauTraTamThoiKhachHang { get; set; } = new List<YeuCauTraTamThoi>();
        public ICollection<SuCo> SuCo { get; set; } = new List<SuCo>();
    }
}
