using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class SuCo
    {
        [Key]
        [Column("id_su_co")]
        public string IdSuCo { get; set; } = null!;

        [Required]
        [Column("id_khach_hang")]
        public string IdKhachHang { get; set; } = null!;

        // Required foreign key per ERD
        [Required]
        [Column("id_nhan_vien")]
        public string IdNhanVien { get; set; } = null!;

        [Required]
        [Column("mo_ta")]
        public string MoTa { get; set; } = null!;

        [Required]
        [Column("thoi_gian_bao_cao")]
        public DateTime ThoiGianBaoCao { get; set; }

        [Column("thoi_gian_xu_ly")]
        public DateTime? ThoiGianXuLy { get; set; }

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        // Navigation properties
        public TaiKhoan KhachHang { get; set; } = null!;
        public TaiKhoan NhanVien { get; set; } = null!;
    }
}
