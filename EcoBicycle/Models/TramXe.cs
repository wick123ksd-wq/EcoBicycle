using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class TramXe
    {
        [Key]
        [Column("id_tram")]
        public string IdTram { get; set; } = null!;
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public string IdTramXe { get => IdTram; set => IdTram = value; }

        [Required]
        [Column("ten_tram")]
        public string TenTram { get; set; } = null!;

        [Required]
        [Column("dia_chi")]
        public string DiaChi { get; set; } = null!;

        [Required]
        [Column("suc_chua")]
        public int SucChua { get; set; }

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        // Navigation
        public ICollection<XeDap> XeDaps { get; set; } = new List<XeDap>();
        public ICollection<PhieuThue> PhieuThuesNhan { get; set; } = new List<PhieuThue>();
        public ICollection<PhieuThue> PhieuThuesTra { get; set; } = new List<PhieuThue>();
    }
}
