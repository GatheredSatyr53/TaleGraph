using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using TaleGraph.Model.Entities;

namespace TaleGraph.Infrastructure
{
    public class TaleGraphDbContext : DbContext
    {
        public DbSet<Project> Projects => Set<Project>();
        public DbSet<Character> Characters => Set<Character>();
        public DbSet<Location> Locations => Set<Location>();
        public DbSet<Scene> Scenes => Set<Scene>();
        public DbSet<Note> Notes => Set<Note>();
        public DbSet<Relationship> Relationships => Set<Relationship>();

        public TaleGraphDbContext(DbContextOptions<TaleGraphDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Relationship>(b =>
            {
                b.HasOne(r => r.FromCharacter)
                    .WithMany()
                    .HasForeignKey(r => r.FromCharacterId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(r => r.ToCharacter)
                    .WithMany()
                    .HasForeignKey(r => r.ToCharacterId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Scene>(b =>
            {
                b.HasOne(s => s.Location)
                    .WithMany()
                    .HasForeignKey(s => s.LocationId)
                    .OnDelete(DeleteBehavior.SetNull);
                b.HasOne(s => s.Parent)
                    .WithMany()
                    .HasForeignKey(s => s.ParentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }

        public static TaleGraphDbContext Open(string path, bool pooling = true)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = pooling,
                ForeignKeys = true,
            };
            var options = new DbContextOptionsBuilder<TaleGraphDbContext>()
                .UseSqlite(connectionString.ToString())
                .Options;
            return new TaleGraphDbContext(options);
        }
    }
}
