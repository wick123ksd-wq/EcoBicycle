using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class ThanhToanNo
    {
        [Key]
        [Column("id_thanh_toan_no")]
        public string IdThanhToanNo { get; set; } = null!;

        [Required]
        [Column("id_khoan_no")]
        public string IdKhoanNo { get; set; } = null!;

        [Required]
        [Column("id_giao_dich")]
        public string IdGiaoDich { get; set; } = null!;

        [Required]
        [Column("so_tien", TypeName = "decimal(15,0)")]
        public decimal SoTien { get; set; }

        [Required]
        [Column("thoi_gian_thanh_toan")]
        public DateTime ThoiGianThanhToan { get; set; }

        // Navigation properties
        public KhoanNo KhoanNo { get; set; } = null!;
        public GiaoDichVi GiaoDichVi { get; set; } = null!;
    }
}
