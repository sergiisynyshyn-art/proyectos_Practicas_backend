using BackEnd.Models;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    
    public DbSet<Usuario> Usuarios { get; set; }
    public DbSet<Scan> Scans { get; set; }
    public DbSet<TargetUsuario> TargetUsuarios { get; set; }
    public DbSet<UsuarioTargetPermitido> UsuarioTargetPermitidos { get; set; }
    public DbSet<Ejecucion> Ejecuciones { get; set; }
    public DbSet<Target> Targets { get; set; }
    public DbSet<OpenPort> OpenPorts { get; set; }
    public DbSet<CPE> CPEs { get; set; }
    public DbSet<CVE> CVEs { get; set; }
    public DbSet<CVE_CPE> CVE_CPEs { get; set; }
    public DbSet<Hallazgo> Hallazgos { get; set; }
    public DbSet<EscaneoPendiente> EscaneosPendientes { get; set; }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        // Usuario
        modelBuilder.Entity<Usuario>()
            .HasKey(u => u.Id);
        modelBuilder.Entity<Usuario>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // UsuarioTargetPermitido
        modelBuilder.Entity<UsuarioTargetPermitido>()
            .HasKey(utp => utp.Id);
        modelBuilder.Entity<UsuarioTargetPermitido>()
            .HasIndex(utp => new { utp.IdUsuario, utp.NormalizedKey })
            .IsUnique();
        modelBuilder.Entity<UsuarioTargetPermitido>()
            .HasOne(utp => utp.Usuario)
            .WithMany(u => u.TargetsPermitidos)
            .HasForeignKey(utp => utp.IdUsuario)
            .OnDelete(DeleteBehavior.Cascade);
        
        // Scan
        modelBuilder.Entity<Scan>()
            .HasKey(s => s.Id);
        modelBuilder.Entity<Scan>()
            .HasOne(s => s.Usuario)
            .WithMany(u => u.Scans)
            .HasForeignKey(s => s.IdUsuario)
            .OnDelete(DeleteBehavior.Cascade);
        
        // TargetUsuario
        modelBuilder.Entity<TargetUsuario>()
            .HasKey(tu => tu.Id);
        modelBuilder.Entity<TargetUsuario>()
            .HasOne(tu => tu.Scan)
            .WithMany(s => s.TargetUsuarios)
            .HasForeignKey(tu => tu.IdScan)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TargetUsuario>()
            .HasOne(tu => tu.UsuarioTargetPermitido)
            .WithMany()
            .HasForeignKey(tu => tu.IdUsuarioTargetPermitido)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<TargetUsuario>()
            .HasIndex(tu => tu.IdUsuarioTargetPermitido);
        
        // Ejecucion
        modelBuilder.Entity<Ejecucion>()
            .HasKey(e => e.Id);
        modelBuilder.Entity<Ejecucion>()
            .HasOne(e => e.Scan)
            .WithMany(s => s.Ejecuciones)
            .HasForeignKey(e => e.IdScan)
            .OnDelete(DeleteBehavior.Cascade);
        
        // Target
        modelBuilder.Entity<Target>()
            .HasKey(t => t.Id);
        modelBuilder.Entity<Target>()
            .HasOne(t => t.Ejecucion)
            .WithMany(e => e.Targets)
            .HasForeignKey(t => t.IdEjecucion)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Target>()
            .HasOne(t => t.TargetPadre)
            .WithMany(t => t.TargetsHijos)
            .HasForeignKey(t => t.IdPadre)
            .OnDelete(DeleteBehavior.Restrict);
        
        // OpenPort
        modelBuilder.Entity<OpenPort>()
            .HasKey(op => op.Id);
        modelBuilder.Entity<OpenPort>()
            .HasOne(op => op.Target)
            .WithMany(t => t.OpenPorts)
            .HasForeignKey(op => op.IdTargets)
            .OnDelete(DeleteBehavior.Cascade);
        
        // CPE
        modelBuilder.Entity<CPE>()
            .HasKey(c => c.Id);
        modelBuilder.Entity<CPE>()
            .HasIndex(c => c.UrlCpe)
            .IsUnique();
        modelBuilder.Entity<CPE>()
            .Property(c => c.Parte)
            .HasDefaultValue("a");
        modelBuilder.Entity<CPE>()
            .Property(c => c.Update)
            .HasDefaultValue("*");
        modelBuilder.Entity<CPE>()
            .Property(c => c.Edition)
            .HasDefaultValue("*");
        modelBuilder.Entity<CPE>()
            .Property(c => c.Language)
            .HasDefaultValue("*");
        modelBuilder.Entity<CPE>()
            .Property(c => c.SwEdition)
            .HasDefaultValue("*");
        modelBuilder.Entity<CPE>()
            .Property(c => c.TargetSw)
            .HasDefaultValue("*");
        modelBuilder.Entity<CPE>()
            .Property(c => c.TargetHw)
            .HasDefaultValue("*");
        modelBuilder.Entity<CPE>()
            .Property(c => c.Other)
            .HasDefaultValue("*");

        // CVE
        modelBuilder.Entity<CVE>()
            .HasKey(c => c.Id);
        modelBuilder.Entity<CVE>()
            .HasIndex(c => c.Codigo)
            .IsUnique();
        modelBuilder.Entity<CVE>()
            .Property(c => c.Referencias)
            .HasDefaultValue("[]");
        modelBuilder.Entity<CVE>()
            .Property(c => c.Cwes)
            .HasDefaultValue("[]");
        modelBuilder.Entity<CVE>()
            .Property(c => c.FechaModificacion)
            .HasDefaultValueSql("NOW()");
        
        // CVE_CPE
        modelBuilder.Entity<CVE_CPE>()
            .HasKey(cc => new { cc.IdCve, cc.IdCpe });
        modelBuilder.Entity<CVE_CPE>()
            .HasOne(cc => cc.CVE)
            .WithMany(c => c.CveCpes)
            .HasForeignKey(cc => cc.IdCve)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<CVE_CPE>()
            .HasOne(cc => cc.CPE)
            .WithMany(c => c.CveCpes)
            .HasForeignKey(cc => cc.IdCpe)
            .OnDelete(DeleteBehavior.Cascade);
        
        // Hallazgo
        modelBuilder.Entity<Hallazgo>()
            .HasKey(h => new { h.IdTargets, h.IdCpe });
        modelBuilder.Entity<Hallazgo>()
            .HasOne(h => h.Target)
            .WithMany(t => t.Hallazgos)
            .HasForeignKey(h => h.IdTargets)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Hallazgo>()
            .HasOne(h => h.CPE)
            .WithMany(c => c.Hallazgos)
            .HasForeignKey(h => h.IdCpe)
            .OnDelete(DeleteBehavior.Cascade);
        
        // EscaneoPendiente
        modelBuilder.Entity<EscaneoPendiente>()
            .HasKey(ep => ep.Id);
        modelBuilder.Entity<EscaneoPendiente>()
            .HasOne(ep => ep.Scan)
            .WithMany()
            .HasForeignKey(ep => ep.IdScan)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<EscaneoPendiente>()
            .HasIndex(ep => ep.Estado);
    }
}
