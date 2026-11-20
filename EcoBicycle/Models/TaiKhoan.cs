using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class TaiKhoan
    {
        [Key]
        [Column("id_tai_khoan")]
        public string IdTaiKhoan { get; set; } = null!;

        [Required]
        [Column("ho_ten")]
        public string HoTen { get; set; } = null!;

        [Required]
        [Column("email")]
        public string Email { get; set; } = null!;

        [Required]
        [Column("mat_khau_ma_hoa")]
        public string MatKhauMaHoa { get; set; } = null!;

        [Required]
        [Column("so_dien_thoai")]
        public string SoDienThoai { get; set; } = null!;

        [Required]
        [Column("vai_tro")]
        public string VaiTro { get; set; } = null!;

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("ngay_tao")]
        public DateTime NgayTao { get; set; }

        // Navigation properties
        public ViDienTu ViDienTu { get; set; } = null!;
        public ICollection<PhieuThue> PhieuThues { get; set; } = new List<PhieuThue>();
        public ICollection<YeuCauHoTro> YeuCauHoTroKhachHang { get; set; } = new List<YeuCauHoTro>();
        public ICollection<YeuCauTraTamThoi> YeuCauTraTamThoiKhachHang { get; set; } = new List<YeuCauTraTamThoi>();
        public ICollection<SuCo> SuCoNhanVien { get; set; } = new List<SuCo>();
        public ICollection<YeuCauHoTro> YeuCauHoTroNhanVien { get; set; } = new List<YeuCauHoTro>();
    }
}
