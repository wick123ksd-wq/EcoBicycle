using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class KhoanNo
    {
        [Key]
        [Column("id_khoan_no", TypeName = "varchar(36)")]
        public string IdKhoanNo { get; set; } = null!;

        [Required]
        [Column("id_tai_khoan", TypeName = "varchar(36)")]
        public string IdTaiKhoan { get; set; } = null!;

        [Required]
        [Column("id_phieu_thue", TypeName = "varchar(36)")]
        public string IdPhieuThue { get; set; } = null!;

        [Required]
        [Column("so_tien_ban_dau", TypeName = "decimal(15,0)")]
        public decimal SoTienBanDau { get; set; }

        [Required]
        [Column("so_tien_con_lai", TypeName = "decimal(15,0)")]
        public decimal SoTienConLai { get; set; }

        [Required]
        [Column("trang_thai", TypeName = "varchar(20)")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("ngay_tao", TypeName = "datetime")]
        public DateTime NgayTao { get; set; }

        [Column("ngay_thanh_toan", TypeName = "datetime")]
        public DateTime? NgayThanhToan { get; set; }

        // Navigation
        public TaiKhoan TaiKhoan { get; set; } = null!;
        public PhieuThue PhieuThue { get; set; } = null!;
        public ICollection<ThanhToanNo> ThanhToanNos { get; set; } = new List<ThanhToanNo>();
    }
}
