using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class ChinhSachGiaThue
    {
        [Key]
        [Column("id_chinh_sach", TypeName = "varchar(36)")]
        public string IdChinhSach { get; set; } = null!;

        [Column("don_gia_gio", TypeName = "decimal(15,0)")]
        public decimal DonGiaGio { get; set; }

        [Required]
        [Column("ngay_bat_dau", TypeName = "datetime")]
        public DateTime NgayBatDau { get; set; }

        [Column("ngay_ket_thuc", TypeName = "datetime")]
        public DateTime? NgayKetThuc { get; set; }

        // Navigation
        public ICollection<PhieuThue> PhieuThues { get; set; } = new List<PhieuThue>();
    }
}
