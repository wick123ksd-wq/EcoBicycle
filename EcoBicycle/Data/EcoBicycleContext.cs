using Microsoft.EntityFrameworkCore;
using EcoBicycle.Models;

namespace EcoBicycle.Data
{
    public class EcoBicycleContext : DbContext
    {
        public EcoBicycleContext(DbContextOptions<EcoBicycleContext> options) : base(options)
        {
        }

        // DbSets
        public DbSet<TaiKhoan> TaiKhoans { get; set; }
        public DbSet<ViDienTu> ViDienTus { get; set; }
        public DbSet<GiaoDichVi> GiaoDichVis { get; set; }
        public DbSet<XeDap> XeDaps { get; set; }
        public DbSet<TramXe> TramXes { get; set; }
        public DbSet<PhieuThue> PhieuThus { get; set; }
        // Alias for test compatibility
        public DbSet<PhieuThue> PhieuThues => PhieuThus;
        public DbSet<ChinhSachGiaThue> ChinhSachGiaThues { get; set; }
        public DbSet<KhoanNo> KhoanNos { get; set; }
        public DbSet<ThanhToanNo> ThanhToanNos { get; set; }
        public DbSet<YeuCauHoTro> YeuCauHoTro { get; set; }
        public DbSet<YeuCauTraTamThoi> YeuCauTraTamThois { get; set; }
        public DbSet<SuCo> SuCo { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Table mappings
            modelBuilder.Entity<TaiKhoan>().ToTable("TAI_KHOAN");
            modelBuilder.Entity<ViDienTu>().ToTable("VI_DIEN_TU");
            modelBuilder.Entity<GiaoDichVi>().ToTable("GIAO_DICH_VI");
            modelBuilder.Entity<XeDap>().ToTable("XE_DAP");
            modelBuilder.Entity<TramXe>().ToTable("TRAM_XE");
            modelBuilder.Entity<PhieuThue>().ToTable("PHIEU_THUE");
            modelBuilder.Entity<ChinhSachGiaThue>().ToTable("CHINH_SACH_GIA_THUE");
            modelBuilder.Entity<KhoanNo>().ToTable("KHOAN_NO");
            modelBuilder.Entity<ThanhToanNo>().ToTable("THANH_TOAN_NO");
            modelBuilder.Entity<YeuCauHoTro>().ToTable("YEU_CAU_HO_TRO");
            modelBuilder.Entity<YeuCauTraTamThoi>().ToTable("YEU_CAU_TRA_TAM_THOI");
            modelBuilder.Entity<SuCo>().ToTable("SU_CO");

            // Primary keys
            modelBuilder.Entity<TaiKhoan>().HasKey(t => t.IdTaiKhoan);
            modelBuilder.Entity<ViDienTu>().HasKey(v => v.IdVi);
            modelBuilder.Entity<GiaoDichVi>().HasKey(g => g.IdGiaoDich);
            modelBuilder.Entity<XeDap>().HasKey(x => x.IdXe);
            modelBuilder.Entity<TramXe>().HasKey(t => t.IdTram);
            modelBuilder.Entity<PhieuThue>().HasKey(p => p.IdPhieuThue);
            modelBuilder.Entity<ChinhSachGiaThue>().HasKey(c => c.IdChinhSach);
            modelBuilder.Entity<KhoanNo>().HasKey(k => k.IdKhoanNo);
            modelBuilder.Entity<ThanhToanNo>().HasKey(t => t.IdThanhToanNo);
            modelBuilder.Entity<YeuCauHoTro>().HasKey(y => y.IdYeuCau);
            modelBuilder.Entity<YeuCauTraTamThoi>().HasKey(y => y.IdYeuCauTra);
            modelBuilder.Entity<SuCo>().HasKey(s => s.IdSuCo);

            // Relationships
            modelBuilder.Entity<TaiKhoan>()
                .HasOne(t => t.ViDienTu)
                .WithOne(v => v.TaiKhoan)
                .HasForeignKey<ViDienTu>(v => v.IdTaiKhoan);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.TaiKhoan)
                .WithMany(t => t.PhieuThues)
                .HasForeignKey(p => p.IdTaiKhoan);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.XeDap)
                .WithMany(x => x.PhieuThues)
                .HasForeignKey(p => p.IdXe);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.ChinhSachGiaThue)
                .WithMany(c => c.PhieuThues)
                .HasForeignKey(p => p.IdChinhSach)
                .IsRequired();

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.TramNhan)
                .WithMany(t => t.PhieuThuesNhan)
                .HasForeignKey(p => p.IdTramNhan)
                .IsRequired();

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.TramTra)
                .WithMany(t => t.PhieuThuesTra)
                .HasForeignKey(p => p.IdTramTra)
                .IsRequired(false);

            modelBuilder.Entity<GiaoDichVi>()
                .HasOne(g => g.ViDienTu)
                .WithMany(v => v.GiaoDichVis)
                .HasForeignKey(g => g.IdVi)
                .IsRequired();

            modelBuilder.Entity<GiaoDichVi>()
                .HasOne(g => g.PhieuThue)
                .WithMany(p => p.GiaoDichVis)
                .HasForeignKey(g => g.IdPhieuThue)
                .IsRequired(false);

            modelBuilder.Entity<ThanhToanNo>()
    .HasOne(t => t.GiaoDichVi)
    .WithOne(g => g.ThanhToanNo)
    .HasForeignKey<ThanhToanNo>(t => t.IdGiaoDich)
    .IsRequired();

            modelBuilder.Entity<KhoanNo>()
                .HasOne(k => k.PhieuThue)
                .WithOne(p => p.KhoanNo)
                .HasForeignKey<KhoanNo>(k => k.IdPhieuThue)
                .IsRequired();

            modelBuilder.Entity<ThanhToanNo>()
                .HasOne(t => t.KhoanNo)
                .WithMany(k => k.ThanhToanNos)
                .HasForeignKey(t => t.IdKhoanNo);

            modelBuilder.Entity<YeuCauHoTro>()
                .HasOne(y => y.KhachHang)
                .WithMany(t => t.YeuCauHoTroKhachHang)
                .HasForeignKey(y => y.IdKhachHang);

            modelBuilder.Entity<YeuCauHoTro>()
                .HasOne(y => y.NhanVien)
                .WithMany()
                .HasForeignKey(y => y.IdNhanVien)
                .IsRequired(false);

            modelBuilder.Entity<YeuCauHoTro>()
                .HasOne(y => y.PhieuThue)
                .WithMany(p => p.YeuCauHoTroKhachHang)
                .HasForeignKey(y => y.IdPhieuThue)
                .IsRequired(false);

            modelBuilder.Entity<YeuCauTraTamThoi>()
                .HasOne(y => y.KhachHang)
                .WithMany(t => t.YeuCauTraTamThoiKhachHang)
                .HasForeignKey(y => y.IdKhachHang);

            modelBuilder.Entity<YeuCauTraTamThoi>()
                .HasOne(y => y.NhanVienXacNhan)
                .WithMany()
                .HasForeignKey(y => y.IdNhanVienXacNhan)
                .IsRequired(false);

            modelBuilder.Entity<YeuCauTraTamThoi>()
                .HasOne(y => y.PhieuThue)
                .WithMany(p => p.YeuCauTraTamThoiKhachHang)
                .HasForeignKey(y => y.IdPhieuThue);

            modelBuilder.Entity<SuCo>()
                .HasOne(s => s.KhachHang)
                .WithMany(t => t.SuCoNhanVien)
                .HasForeignKey(s => s.IdKhachHang);

            modelBuilder.Entity<SuCo>()
                .HasOne(s => s.NhanVien)
                .WithMany()
                .HasForeignKey(s => s.IdNhanVien);

            // Decimal configurations for monetary columns
            modelBuilder.Entity<ViDienTu>(entity => entity.Property(v => v.SoDuKhaDung).HasColumnType("decimal(15,0)"));
            modelBuilder.Entity<PhieuThue>(entity =>
            {
                entity.Property(p => p.DonGiaApDung).HasColumnType("decimal(15,0)");
                entity.Property(p => p.ChiPhiThucTe).HasColumnType("decimal(15,0)");
            });
            modelBuilder.Entity<GiaoDichVi>(entity => entity.Property(g => g.SoTien).HasColumnType("decimal(15,0)"));
            modelBuilder.Entity<ChinhSachGiaThue>(entity => entity.Property(c => c.DonGiaGio).HasColumnType("decimal(15,0)"));
            modelBuilder.Entity<KhoanNo>(entity =>
            {
                entity.Property(k => k.SoTienBanDau).HasColumnType("decimal(15,0)");
                entity.Property(k => k.SoTienConLai).HasColumnType("decimal(15,0)");
            });
            modelBuilder.Entity<ThanhToanNo>(entity => entity.Property(t => t.SoTien).HasColumnType("decimal(15,0)"));
        }
    }
}
