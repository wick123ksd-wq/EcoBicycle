using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class KhoanNo
    {
        [Key]
        [Column("id_khoan_no")]
        public string IdKhoanNo { get; set; } = null!;

        [Required]
        [Column("id_phieu_thue")]
        public string IdPhieuThue { get; set; } = null!;

        [Required]
        [Column("so_tien_ban_dau", TypeName = "decimal(15,0)")]
        public decimal SoTienBanDau { get; set; }

        [Required]
        [Column("so_tien_con_lai", TypeName = "decimal(15,0)")]
        public decimal SoTienConLai { get; set; }

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("ngay_tao")]
        public DateTime NgayTao { get; set; }

        [Column("ngay_thanh_toan")]
        public DateTime? NgayThanhToan { get; set; }

        // Navigation
        public PhieuThue PhieuThue { get; set; } = null!;
        public ICollection<ThanhToanNo> ThanhToanNos { get; set; } = new List<ThanhToanNo>();
    }
}
