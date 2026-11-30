using EcoBicycle.Models;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Data
{
    public class EcoBicycleContext : DbContext
    {
        public EcoBicycleContext(DbContextOptions<EcoBicycleContext> options) : base(options)
        {
        }

        public DbSet<TaiKhoan> TaiKhoans { get; set; }
        public DbSet<ViDienTu> ViDienTus { get; set; }
        public DbSet<GiaoDichVi> GiaoDichVis { get; set; }
        public DbSet<XeDap> XeDaps { get; set; }
        public DbSet<TramXe> TramXes { get; set; }
        public DbSet<PhieuThue> PhieuThus { get; set; }
        public DbSet<PhieuThue> PhieuThues => PhieuThus;
        public DbSet<ChinhSachGiaThue> ChinhSachGiaThues { get; set; }
        public DbSet<KhoanNo> KhoanNos { get; set; }
        public DbSet<ThanhToanNo> ThanhToanNos { get; set; }
        public DbSet<YeuCauHoTro> YeuCauHoTro { get; set; }
        public DbSet<YeuCauTraTamThoi> YeuCauTraTamThois { get; set; }
        public DbSet<SuCo> SuCo { get; set; }
        public DbSet<YeuCauNapTien> YeuCauNapTiens { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TaiKhoan>().ToTable("TAI_KHOAN");
            modelBuilder.Entity<ViDienTu>().ToTable("VI_DIEN_TU");
            modelBuilder.Entity<GiaoDichVi>().ToTable("GIAO_DICH_VI");
            modelBuilder.Entity<XeDap>().ToTable("XE_DAP");
            modelBuilder.Entity<TramXe>().ToTable("TRAM_XE", table =>
                table.HasCheckConstraint("CK_TRAM_XE_SUC_CHUA_NONNEGATIVE", "[suc_chua] >= 0"));
            modelBuilder.Entity<PhieuThue>().ToTable("PHIEU_THUE");
            modelBuilder.Entity<ChinhSachGiaThue>().ToTable("CHINH_SACH_GIA_THUE");
            modelBuilder.Entity<KhoanNo>().ToTable("KHOAN_NO", table =>
            {
                table.HasCheckConstraint("CK_KHOAN_NO_SO_TIEN_BAN_DAU_POSITIVE", "[so_tien_ban_dau] > 0");
                table.HasCheckConstraint("CK_KHOAN_NO_SO_TIEN_CON_LAI_RANGE", "[so_tien_con_lai] >= 0 AND [so_tien_con_lai] <= [so_tien_ban_dau]");
            });
            modelBuilder.Entity<ThanhToanNo>().ToTable("THANH_TOAN_NO", table =>
                table.HasCheckConstraint("CK_THANH_TOAN_NO_SO_TIEN_POSITIVE", "[so_tien] > 0"));
            modelBuilder.Entity<YeuCauHoTro>().ToTable("YEU_CAU_HO_TRO");
            modelBuilder.Entity<YeuCauTraTamThoi>().ToTable("YEU_CAU_TRA_TAM_THOI");
            modelBuilder.Entity<SuCo>().ToTable("SU_CO");
            modelBuilder.Entity<YeuCauNapTien>().ToTable("YEU_CAU_NAP_TIEN", table =>
                table.HasCheckConstraint("CK_YEU_CAU_NAP_TIEN_AMOUNT_POSITIVE", "[so_tien] > 0"));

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

            modelBuilder.Entity<TaiKhoan>().HasIndex(t => t.Email).IsUnique();
            modelBuilder.Entity<XeDap>().HasIndex(x => x.MaQr).IsUnique();
            modelBuilder.Entity<ViDienTu>().HasIndex(v => v.IdTaiKhoan).IsUnique();
            modelBuilder.Entity<KhoanNo>().HasIndex(k => k.IdPhieuThue).IsUnique();
            modelBuilder.Entity<ThanhToanNo>().HasIndex(t => t.IdGiaoDich).IsUnique();
            modelBuilder.Entity<YeuCauNapTien>().HasIndex(r => r.MaChuyenKhoan).IsUnique();
            modelBuilder.Entity<YeuCauNapTien>().HasIndex(r => r.MaGiaoDichXacNhan)
                .IsUnique().HasFilter("[ma_giao_dich_xac_nhan] IS NOT NULL");
            modelBuilder.Entity<YeuCauNapTien>().HasIndex(r => r.IdGiaoDichVi)
                .IsUnique().HasFilter("[id_giao_dich_vi] IS NOT NULL");
            modelBuilder.Entity<ViDienTu>()
                .Property(v => v.SoDuKhaDung)
                .HasDefaultValue(0m);

            modelBuilder.Entity<ViDienTu>()
                .HasOne(v => v.TaiKhoan)
                .WithOne(t => t.ViDienTu)
                .HasForeignKey<ViDienTu>(v => v.IdTaiKhoan)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.TaiKhoan)
                .WithMany(t => t.PhieuThues)
                .HasForeignKey(p => p.IdTaiKhoan)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<XeDap>()
                .HasOne(x => x.TramXe)
                .WithMany(t => t.XeDaps)
                .HasForeignKey(x => x.IdTram)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.XeDap)
                .WithMany(x => x.PhieuThues)
                .HasForeignKey(p => p.IdXe)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.ChinhSachGiaThue)
                .WithMany(c => c.PhieuThues)
                .HasForeignKey(p => p.IdChinhSach)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.TramNhan)
                .WithMany(t => t.PhieuThuesNhan)
                .HasForeignKey(p => p.IdTramNhan)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<PhieuThue>()
                .HasOne(p => p.TramTra)
                .WithMany(t => t.PhieuThuesTra)
                .HasForeignKey(p => p.IdTramTra)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<GiaoDichVi>()
                .HasOne(g => g.ViDienTu)
                .WithMany(v => v.GiaoDichVis)
                .HasForeignKey(g => g.IdVi)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<GiaoDichVi>()
                .HasOne(g => g.PhieuThue)
                .WithMany(p => p.GiaoDichVis)
                .HasForeignKey(g => g.IdPhieuThue)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<ThanhToanNo>()
                .HasOne(t => t.GiaoDichVi)
                .WithOne(g => g.ThanhToanNo)
                .HasForeignKey<ThanhToanNo>(t => t.IdGiaoDich)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<KhoanNo>()
                .HasOne(k => k.TaiKhoan)
                .WithMany(t => t.KhoanNos)
                .HasForeignKey(k => k.IdTaiKhoan)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<KhoanNo>()
                .HasOne(k => k.PhieuThue)
                .WithOne(p => p.KhoanNo)
                .HasForeignKey<KhoanNo>(k => k.IdPhieuThue)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<ThanhToanNo>()
                .HasOne(t => t.KhoanNo)
                .WithMany(k => k.ThanhToanNos)
                .HasForeignKey(t => t.IdKhoanNo)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauHoTro>()
                .HasOne(y => y.KhachHang)
                .WithMany(t => t.YeuCauHoTroKhachHang)
                .HasForeignKey(y => y.IdKhachHang)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauHoTro>()
                .HasOne(y => y.NhanVien)
                .WithMany(t => t.YeuCauHoTroNhanVien)
                .HasForeignKey(y => y.IdNhanVienXuLy)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauHoTro>()
                .HasOne(y => y.PhieuThue)
                .WithMany(p => p.YeuCauHoTroKhachHang)
                .HasForeignKey(y => y.IdPhieuThue)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauTraTamThoi>()
                .HasOne(y => y.KhachHang)
                .WithMany(t => t.YeuCauTraTamThoiKhachHang)
                .HasForeignKey(y => y.IdKhachHang)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauTraTamThoi>()
                .HasOne(y => y.NhanVienXacNhan)
                .WithMany()
                .HasForeignKey(y => y.IdNhanVienXacNhan)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauTraTamThoi>()
                .HasOne(y => y.PhieuThue)
                .WithMany(p => p.YeuCauTraTamThoiKhachHang)
                .HasForeignKey(y => y.IdPhieuThue)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<SuCo>()
                .HasOne(s => s.XeDap)
                .WithMany(x => x.SuCos)
                .HasForeignKey(s => s.IdXe)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<SuCo>()
                .HasOne(s => s.PhieuThue)
                .WithMany(p => p.SuCo)
                .HasForeignKey(s => s.IdPhieuThue)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<SuCo>()
                .HasOne(s => s.NhanVienGhiNhan)
                .WithMany(t => t.SuCoNhanVien)
                .HasForeignKey(s => s.IdNhanVienGhiNhan)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauNapTien>()
                .HasOne(r => r.KhachHang)
                .WithMany(t => t.YeuCauNapTienKhachHang)
                .HasForeignKey(r => r.IdTaiKhoan)
                .IsRequired()
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauNapTien>()
                .HasOne(r => r.AdminXuLy)
                .WithMany(t => t.YeuCauNapTienXuLy)
                .HasForeignKey(r => r.IdAdminXuLy)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<YeuCauNapTien>()
                .HasOne(r => r.GiaoDichVi)
                .WithOne()
                .HasForeignKey<YeuCauNapTien>(r => r.IdGiaoDichVi)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<ViDienTu>().Property(v => v.SoDuKhaDung).HasColumnType("decimal(15,0)");
            modelBuilder.Entity<GiaoDichVi>().Property(g => g.SoTien).HasColumnType("decimal(15,0)");
            modelBuilder.Entity<PhieuThue>(entity =>
            {
                entity.Property(p => p.DonGiaApDung).HasColumnType("decimal(15,0)");
                entity.Property(p => p.ChiPhiThucTe).HasColumnType("decimal(15,0)");
            });
            modelBuilder.Entity<ChinhSachGiaThue>().Property(c => c.DonGiaGio).HasColumnType("decimal(15,0)");
            modelBuilder.Entity<KhoanNo>(entity =>
            {
                entity.Property(k => k.SoTienBanDau).HasColumnType("decimal(15,0)");
                entity.Property(k => k.SoTienConLai).HasColumnType("decimal(15,0)");
            });
            modelBuilder.Entity<ThanhToanNo>().Property(t => t.SoTien).HasColumnType("decimal(15,0)");
        }
    }
}
