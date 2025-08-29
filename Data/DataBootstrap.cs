// Data/DataBootstrap.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Optica.Data
{
    // ---------- MODELOS ----------
    public class Cliente
    {
        public string Cedula { get; set; } = default!;
        public string Nombre { get; set; } = default!;
        public DateTime FechaNacimiento { get; set; }
        public string? Telefono { get; set; }
        public ICollection<Cita> Citas { get; set; } = new List<Cita>();
    }

    public class Cita
    {
        public int Id { get; set; }
        public string CedulaCliente { get; set; } = default!;
        public DateTime FechaInicio { get; set; }
        public DateTime FechaFin { get; set; }
        public string Servicio { get; set; } = default!;
        public string? Profesional { get; set; }
        public string Estado { get; set; } = "Programada";
        public string? Observaciones { get; set; }
        public Cliente Cliente { get; set; } = default!;
    }

    // ---------- DB CONTEXT ----------
    public class OpticaDbContext : DbContext
    {
        public DbSet<Cliente> Clientes => Set<Cliente>();
        public DbSet<Cita> Citas => Set<Cita>();
        public string DbPath { get; }

        public OpticaDbContext()
        {
            var folder = AppDomain.CurrentDomain.BaseDirectory;
            DbPath = System.IO.Path.Combine(folder, "optica.db");
        }

        protected override void OnConfiguring(DbContextOptionsBuilder options)
            => options.UseSqlite($"Data Source={DbPath}");

        protected override void OnModelCreating(ModelBuilder mb)
        {
            mb.Entity<Cliente>(e =>
            {
                e.HasKey(x => x.Cedula);
                e.Property(x => x.Nombre).IsRequired();
                e.Property(x => x.FechaNacimiento).IsRequired();
            });

            mb.Entity<Cita>(e =>
            {
                e.HasKey(x => x.Id);
                e.HasIndex(x => x.FechaInicio);
                e.HasIndex(x => x.CedulaCliente);
                e.Property(x => x.Servicio).IsRequired();
                e.Property(x => x.Estado).HasDefaultValue("Programada");

                e.HasOne(x => x.Cliente)
                 .WithMany(c => c.Citas)
                 .HasForeignKey(x => x.CedulaCliente)
                 .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }

    // ---------- SERVICIO ----------
    public class AgendaService
    {
        private readonly OpticaDbContext _db;
        public AgendaService(OpticaDbContext db) => _db = db;

        public async Task<Cliente> EnsureClienteAsync(Cliente c, CancellationToken ct = default)
        {
            var existing = await _db.Clientes.FindAsync(new object?[] { c.Cedula }, ct);
            if (existing is null)
            {
                _db.Clientes.Add(c);
                await _db.SaveChangesAsync(ct);
                return c;
            }
            return existing;
        }

        public async Task<bool> ExisteChoqueAsync(DateTime inicio, DateTime fin, string? profesional = null, int? ignorarId = null, CancellationToken ct = default)
        {
            var q = _db.Citas.AsQueryable();
            if (!string.IsNullOrWhiteSpace(profesional))
                q = q.Where(c => c.Profesional == profesional);
            if (ignorarId.HasValue)
                q = q.Where(c => c.Id != ignorarId.Value);

            return await q.AnyAsync(c => inicio < c.FechaFin && fin > c.FechaInicio, ct);
        }

        public async Task<Cita> CrearCitaAsync(Cita cita, CancellationToken ct = default)
        {
            if (cita.FechaFin <= cita.FechaInicio)
                throw new InvalidOperationException("La hora fin debe ser mayor que la de inicio.");
            if (await ExisteChoqueAsync(cita.FechaInicio, cita.FechaFin, cita.Profesional, null, ct))
                throw new InvalidOperationException("Existe un cruce de horario.");

            _db.Citas.Add(cita);
            await _db.SaveChangesAsync(ct);
            return cita;
        }

        public async Task<Cita?> ActualizarCitaAsync(Cita cita, CancellationToken ct = default)
        {
            if (await ExisteChoqueAsync(cita.FechaInicio, cita.FechaFin, cita.Profesional, cita.Id, ct))
                throw new InvalidOperationException("Existe un cruce de horario.");
            _db.Citas.Update(cita);
            await _db.SaveChangesAsync(ct);
            return cita;
        }

        public async Task EliminarCitaAsync(int id, CancellationToken ct = default)
        {
            var c = await _db.Citas.FindAsync(new object?[] { id }, ct);
            if (c is null) return;
            _db.Citas.Remove(c);
            await _db.SaveChangesAsync(ct);
        }

        public Task<List<Cita>> ObtenerCitasPorRangoAsync(DateTime desde, DateTime hasta, CancellationToken ct = default)
        {
            return _db.Citas.Include(c => c.Cliente)
                            .Where(c => c.FechaInicio >= desde && c.FechaInicio < hasta)
                            .OrderBy(c => c.FechaInicio)
                            .ToListAsync(ct);
        }

        public Task<int> ContarCitasHoyAsync(CancellationToken ct = default)
        {
            var hoy = DateTime.Today;
            var maniana = hoy.AddDays(1);
            return _db.Citas.CountAsync(c => c.FechaInicio >= hoy && c.FechaInicio < maniana, ct);
        }
    }
}
