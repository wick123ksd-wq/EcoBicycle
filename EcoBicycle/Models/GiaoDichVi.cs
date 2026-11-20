using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class GiaoDichVi
    {
        [Key]
        [Column("id_giao_dich")]
        public string IdGiaoDich { get; set; } = null!;

                [Required]
        [Column("id_vi")]
        public string IdVi { get; set; } = null!;

        [Column("id_phieu_thue")]
        public string? IdPhieuThue { get; set; } // nullable

        [Required]
        [Column("so_tien", TypeName = "decimal(15,0)")]
        public decimal SoTien { get; set; }

        [Required]
        [Column("loai_giao_dich")]
        public string LoaiGiaoDich { get; set; } = null!;

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("thoi_gian_tao")]
        public DateTime ThoiGianTao { get; set; }

        // Navigation properties
        [ForeignKey("IdVi")]
        public ViDienTu ViDienTu { get; set; } = null!;
        public PhieuThue? PhieuThue { get; set; }
        public ThanhToanNo? ThanhToanNo { get; set; }
    }
}
