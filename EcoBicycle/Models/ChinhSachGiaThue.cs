using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class ChinhSachGiaThue
    {
        [Key]
        [Column("id_chinh_sach")]
        public string IdChinhSach { get; set; } = null!;
        [Column("don_gia_ap_dung", TypeName = "decimal(15,0)")]
        public decimal DonGiaApDung { get; set; }

        [Column("don_gia_gio", TypeName = "decimal(15,0)")]
        public decimal DonGiaGio { get; set; }

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("id_tram")]
        public string IdTram { get; set; } = null!;

        [Required]
        [Column("ten_chinh_sach")]
        public string TenChinhSach { get; set; } = null!;

        // Navigation
        public ICollection<PhieuThue> PhieuThues { get; set; } = new List<PhieuThue>();
    }
}
