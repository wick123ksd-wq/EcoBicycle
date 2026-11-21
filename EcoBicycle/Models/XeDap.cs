using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class XeDap
    {
        [Key]
        [Column("id_xe", TypeName = "varchar(36)")]
        public string IdXe { get; set; } = null!;

        [Required]
        [Column("id_tram", TypeName = "varchar(36)")]
        public string IdTram { get; set; } = null!;

        [Required]
        [Column("ma_qr", TypeName = "varchar(255)")]
        public string MaQr { get; set; } = null!;

        [Required]
        [Column("ten_xe", TypeName = "nvarchar(100)")]
        public string TenXe { get; set; } = null!;

        [Required]
        [Column("trang_thai", TypeName = "varchar(20)")]
        public string TrangThai { get; set; } = null!;

        // Alias properties for compatibility with tests
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public string IdTramXe { get => IdTram; set => IdTram = value; }

        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public string MaXe { get => MaQr; set => MaQr = value; }

        // Navigation
        public TramXe TramXe { get; set; } = null!;
        public ICollection<PhieuThue> PhieuThues { get; set; } = new List<PhieuThue>();
        public ICollection<SuCo> SuCos { get; set; } = new List<SuCo>();
    }
}
