using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class XeDap
    {
        [Key]
        [Column("id_xe")]
        public string IdXe { get; set; } = null!;

        [Required]
        [Column("id_tram")]
        public string IdTram { get; set; } = null!;

        [Required]
        [Column("ma_qr")]
        public string MaQr { get; set; } = null!;

        [Required]
        [Column("ten_xe")]
        public string TenXe { get; set; } = null!;

        [Required]
        [Column("loai_xe")]
        public string LoaiXe { get; set; } = null!;

        [Required]
        [Column("so_ghe")]
        public int SoGhe { get; set; }

        [Required]
        [Column("giam_gia", TypeName = "decimal(15,0)")]
        public decimal GiamGia { get; set; }

        [Required]
        [Column("trang_thai")]
        public string TrangThai { get; set; } = null!;

        // Alias properties for compatibility with tests
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public string IdTramXe { get => IdTram; set => IdTram = value; }

        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public string MaXe { get => MaQr; set => MaQr = value; }

        // Navigation
        public TramXe TramXe { get; set; } = null!;
        public ICollection<PhieuThue> PhieuThues { get; set; } = new List<PhieuThue>();
    }
}
