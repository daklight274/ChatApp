using ChatApp.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatApp.Infrastructure.Data
{
    public class AppDbContext : IdentityDbContext<User>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Room> Rooms => Set<Room>();
        public DbSet<Message> Messages => Set<Message>();
        public DbSet<RoomMember> RoomMembers => Set<RoomMember>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Room
            modelBuilder.Entity<Room>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.Name).IsRequired().HasMaxLength(100);

                e.HasOne(x => x.CreatedByUser)
                 .WithMany()
                 .HasForeignKey(x => x.CreatedByUserId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // Message
            modelBuilder.Entity<Message>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.Content).IsRequired().HasMaxLength(2000);

                e.HasOne(x => x.User)
                 .WithMany(x => x.Messages)
                 .HasForeignKey(x => x.UserId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Room)
                 .WithMany(x => x.Messages)
                 .HasForeignKey(x => x.RoomId)
                 .OnDelete(DeleteBehavior.Cascade);

                // Index để load lịch sử chat nhanh
                e.HasIndex(x => new { x.RoomId, x.SentAt });
            });

            // RoomMember
            modelBuilder.Entity<RoomMember>(e =>
            {
                e.HasKey(x => x.Id);

                e.HasOne(x => x.User)
                 .WithMany(x => x.RoomMembers)
                 .HasForeignKey(x => x.UserId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Room)
                 .WithMany(x => x.Members)
                 .HasForeignKey(x => x.RoomId)
                 .OnDelete(DeleteBehavior.Cascade);

                // Mỗi user chỉ join 1 lần trong 1 phòng
                e.HasIndex(x => new { x.UserId, x.RoomId }).IsUnique();
            });
        }
    }
}
