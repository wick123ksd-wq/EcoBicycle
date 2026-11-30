using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class TaiKhoan
    {
        [Key]
        [Column("id_tai_khoan", TypeName = "varchar(36)")]
        public string IdTaiKhoan { get; set; } = null!;

        [Required]
        [Column("ho_ten", TypeName = "nvarchar(100)")]
        public string HoTen { get; set; } = null!;

        [Required]
        [Column("email", TypeName = "varchar(255)")]
        public string Email { get; set; } = null!;

        [Required]
        [Column("mat_khau_ma_hoa", TypeName = "varchar(255)")]
        public string MatKhauMaHoa { get; set; } = null!;

        [Column("so_dien_thoai", TypeName = "varchar(20)")]
        public string? SoDienThoai { get; set; }

        [Required]
        [Column("vai_tro", TypeName = "varchar(20)")]
        public string VaiTro { get; set; } = null!;

        [Required]
        [Column("trang_thai", TypeName = "varchar(20)")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("ngay_tao", TypeName = "datetime")]
        public DateTime NgayTao { get; set; }

        // Navigation properties
        public ViDienTu ViDienTu { get; set; } = null!;
        public ICollection<PhieuThue> PhieuThues { get; set; } = new List<PhieuThue>();
        public ICollection<KhoanNo> KhoanNos { get; set; } = new List<KhoanNo>();
        public ICollection<YeuCauHoTro> YeuCauHoTroKhachHang { get; set; } = new List<YeuCauHoTro>();
        public ICollection<YeuCauTraTamThoi> YeuCauTraTamThoiKhachHang { get; set; } = new List<YeuCauTraTamThoi>();
        public ICollection<SuCo> SuCoNhanVien { get; set; } = new List<SuCo>();
        public ICollection<YeuCauHoTro> YeuCauHoTroNhanVien { get; set; } = new List<YeuCauHoTro>();
        public ICollection<YeuCauNapTien> YeuCauNapTienKhachHang { get; set; } = new List<YeuCauNapTien>();
        public ICollection<YeuCauNapTien> YeuCauNapTienXuLy { get; set; } = new List<YeuCauNapTien>();
    }
}
