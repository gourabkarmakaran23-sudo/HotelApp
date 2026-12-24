using HotelRestaurant.Core.Entities;
using HotelRestaurant.Core.Entities.HouseKeeping;
using Microsoft.EntityFrameworkCore;

namespace HotelRestaurant.Infrastructure.Data
{
    public sealed class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<Company> Companies => Set<Company>();
        public DbSet<Hotel> Hotels => Set<Hotel>();
        public DbSet<ApplicationMenu> ApplicationMenus => Set<ApplicationMenu>();
        public DbSet<RoleMenuPermission> RoleMenuPermissions => Set<RoleMenuPermission>();
        public DbSet<Room> Rooms => Set<Room>();
        public DbSet<RoomTypes> RoomTypes => Set<RoomTypes>();

        public DbSet<RoomTypeFacility> RoomTypeFacility => Set<RoomTypeFacility>();
        public DbSet<Guest> Guests => Set<Guest>();
        public DbSet<BookingGuest> BookingGuests => Set<BookingGuest>();
        public DbSet<BookingDocument> BookingDocuments => Set<BookingDocument>();
        public DbSet<ApplicationUser> ApplicationUsers => Set<ApplicationUser>();
        //public DbSet<Reservation> Reservations => Set<Reservation>();
        public DbSet<Booking> Bookings => Set<Booking>();
        public DbSet<BookingDueTransfer> BookingDueTransfers => Set<BookingDueTransfer>();
        public DbSet<ReservationRoom> ReservationRooms => Set<ReservationRoom>();
        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<MenuItem> MenuItems => Set<MenuItem>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<Invoice> Invoices => Set<Invoice>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();

        #region Master Data Context Configuration
        public DbSet<Currency> Currencies => Set<Currency>();
        public DbSet<PaymentMethods> PaymentMethods => Set<PaymentMethods>();
        public DbSet<CommissionAgent> CommissionAgents => Set<CommissionAgent>();

        public DbSet<FinancialYear> FinancialYears => Set<FinancialYear>();
        public DbSet<AgentCommission> AgentCommissions => Set<AgentCommission>();

        public DbSet<WakeUpCall> WakeUpCalls => Set<WakeUpCall>();

        public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
        public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();

        public DbSet<OpeningBalance> OpeningBalances => Set<OpeningBalance>();

        #endregion
        #region Other Payment
        // DbSet রেজিস্টার করুন
        public DbSet<OtherPaymentInvoice> OtherPaymentInvoices => Set<OtherPaymentInvoice>();
        public DbSet<OtherPaymentInvoiceItem> OtherPaymentInvoiceItems => Set<OtherPaymentInvoiceItem>();
        #endregion
        #region Tax, Promocode, Amenities
        // ==========================================================
        // 🆕 নতুন ৪টি Master Data ও Room Settings DbSet যুক্ত করা হলো
        // ==========================================================
        public DbSet<Tax> Taxes => Set<Tax>();
        public DbSet<Promocode> Promocodes => Set<Promocode>();
        public DbSet<CancellationPolicy> CancellationPolicies => Set<CancellationPolicy>();
        public DbSet<Amenity> Amenities => Set<Amenity>();

        #endregion
        #region Cancellation & Refund Management
        public DbSet<RefundRecord> RefundRecords { get; set; } = null!;
        #endregion

        // 1. Expose DbSets
        public DbSet<BedType> BedTypes => Set<BedType>();
        public DbSet<BookingType> BookingTypes => Set<BookingType>();
        public DbSet<BookingSource> BookingSources => Set<BookingSource>();
        public DbSet<BookingReferenceOption> BookingReferenceOptions => Set<BookingReferenceOption>();
        public DbSet<GuestTitle> GuestTitles => Set<GuestTitle>();

        // 1. Append definitions to your DbSets entries
        public DbSet<Complementary> Complementaries => Set<Complementary>();
        public DbSet<FloorPlan> FloorPlans => Set<FloorPlan>();

        #region  House Keeping
        // AppDbContext.cs এর ভেতরে এই লাইনগুলো যোগ করুন:
        public DbSet<RoomCleaning> RoomCleanings { get; set; }
        public DbSet<HouseKeepingChecklist> HouseKeepingChecklists { get; set; }
        public DbSet<LaundryLog> LaundryLogs { get; set; }
        public DbSet<LaundryPayment> LaundryPayments { get; set; }
        #endregion

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<WakeUpCall>(entity =>
            {
                // Enforce exact table name configuration mapping rule matching PostgreSQL context
                entity.ToTable("WakeUpCalls");
                entity.HasKey(e => e.Id);
            });
            #region Other Payment
            modelBuilder.Entity<OtherPaymentInvoice>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.InvoiceNo).IsRequired().HasMaxLength(50);
                entity.Property(e => e.CustomerName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Mobile).IsRequired().HasMaxLength(15);

                // One-To-Many config with cascade delete for grid items
                entity.HasMany(e => e.Items)
                    .WithOne(d => d.OtherPaymentInvoice)
                    .HasForeignKey(d => d.OtherPaymentInvoiceId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<OtherPaymentInvoiceItem>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Description).IsRequired().HasMaxLength(250);
            });

            #endregion

            // Configuration rules for Purchase Item Tracking Ledger
            modelBuilder.Entity<PurchaseItem>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.ItemName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.SupplierName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.InvoiceNumber).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Unit).HasMaxLength(50);

                // Strict accounting precision mapping matrix overrides
                entity.Property(e => e.Quantity).HasPrecision(12, 3);
                entity.Property(e => e.Rate).HasPrecision(18, 2);
                entity.Property(e => e.TotalAmount).HasPrecision(18, 2);
            });

            // Configuration rules for Purchase Return Ledger
            modelBuilder.Entity<PurchaseReturn>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.ItemName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.SupplierName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.ReferenceInvoiceNo).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Unit).HasMaxLength(50);
                entity.Property(e => e.ReasonForReturn).IsRequired().HasMaxLength(500);

                // Strict accounting precision mapping matrix overrides
                entity.Property(e => e.ReturnQuantity).HasPrecision(12, 3);
                entity.Property(e => e.RefundRate).HasPrecision(18, 2);
                entity.Property(e => e.TotalRefundAmount).HasPrecision(18, 2);
            });

            // ⬇️ ADD THIS CONFIGURATION BLOCK HERE
            modelBuilder.Entity<RoomTypeFacility>(entity =>
            {
                // Define the composite key configuration using both foreign keys
                // (Verify that the property names match your actual RoomTypeFacility class exactly)
                entity.HasKey(rtf => new { rtf.RoomTypeId, rtf.RoomFacilityId });

                // Explicitly establish the relationship mapping back to RoomTypes
                entity.HasOne(rtf => rtf.RoomType)
                      .WithMany(rt => rt.RoomTypeFacilities) // or whatever your navigation property name is
                      .HasForeignKey(rtf => rtf.RoomTypeId)
                      .OnDelete(DeleteBehavior.Cascade);

                // If you have a Facility entity mapping as well, define it here:
                /*
                entity.HasOne(rtf => rtf.Facility)
                      .WithMany(f => f.RoomTypeFacilities)
                      .HasForeignKey(rtf => rtf.FacilityId)
                      .OnDelete(DeleteBehavior.Cascade);
                */
            });

            modelBuilder.Entity<Company>(entity =>
            {
                entity.Property(c => c.Name).IsRequired().HasMaxLength(150);
                entity.Property(c => c.LegalRegistrationNumber).HasMaxLength(100);
                entity.Property(c => c.Address).HasMaxLength(250);
                entity.Property(c => c.City).HasMaxLength(100);
                entity.Property(c => c.Country).HasMaxLength(100);
                entity.Property(c => c.Phone).HasMaxLength(30);
                entity.Property(c => c.Email).HasMaxLength(150);
            });

            modelBuilder.Entity<Hotel>(entity =>
            {
                entity.Property(h => h.Name).IsRequired().HasMaxLength(150);
                entity.Property(h => h.Address).HasMaxLength(250);
                entity.Property(h => h.City).HasMaxLength(100);
                entity.Property(h => h.Country).HasMaxLength(100);
                entity.Property(h => h.Phone).HasMaxLength(30);
                entity.Property(h => h.Email).HasMaxLength(150);
                entity.Property(h => h.Rating).HasPrecision(3, 2);
                entity.Property(h => h.LogoUrl).HasMaxLength(2048);
                entity.Property(h => h.ChildExtraBedAgeThreshold).HasDefaultValue(6);
                entity.Property(h => h.ChildExtraBedCharge).HasPrecision(12, 2).HasDefaultValue(300m);
                entity.Property(h => h.CheckoutGracePeriodMinutes).HasDefaultValue(60);
                entity.Property(h => h.CheckoutHourlyCharge).HasPrecision(12, 2).HasDefaultValue(0m);
                entity.HasOne(h => h.Company)
                    .WithMany(c => c.Hotels)
                    .HasForeignKey(h => h.CompanyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Room>(entity =>
            {
                entity.Property(r => r.RoomNumber).IsRequired().HasMaxLength(20);
                entity.Property(r => r.Price).HasPrecision(12, 2);
                entity.Property(r => r.Description).HasMaxLength(500);
                entity.HasOne(r => r.Hotel)
                    .WithMany(h => h.Rooms)
                    .HasForeignKey(r => r.HotelId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Guest>(entity =>
            {
                entity.Property(g => g.FirstName).IsRequired().HasMaxLength(100);
                entity.Property(g => g.LastName).IsRequired().HasMaxLength(100);
                entity.Property(g => g.Email).HasMaxLength(150);
                entity.Property(g => g.Phone).HasMaxLength(50);
                entity.Property(g => g.Address).HasMaxLength(250);
                entity.Property(g => g.NationalId).HasMaxLength(100);
            });

            modelBuilder.Entity<ApplicationUser>(entity =>
            {
                entity.Property(u => u.UserName).IsRequired().HasMaxLength(100);
                entity.Property(u => u.FullName).IsRequired().HasMaxLength(200);
                entity.Property(u => u.Email).IsRequired().HasMaxLength(150);
                entity.Property(u => u.PasswordHash).IsRequired();
                entity.Property(u => u.Role).IsRequired().HasMaxLength(50);
                entity.HasIndex(u => u.Email).IsUnique();
                entity.HasIndex(u => u.UserName).IsUnique();
                entity.HasOne(u => u.Hotel)
                    .WithMany()
                    .HasForeignKey(u => u.HotelId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(u => u.Company)
                    .WithMany()
                    .HasForeignKey(u => u.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ApplicationMenu>(entity =>
            {
                entity.ToTable("ApplicationMenus");
                entity.HasKey(menu => menu.Id);
                entity.Property(menu => menu.Route).IsRequired().HasMaxLength(150);
                entity.Property(menu => menu.Label).IsRequired().HasMaxLength(100);
                entity.Property(menu => menu.Category).IsRequired().HasMaxLength(80);
                entity.HasIndex(menu => menu.Route).IsUnique();
            });

            modelBuilder.Entity<RoleMenuPermission>(entity =>
            {
                entity.ToTable("RoleMenuPermissions");
                entity.HasKey(permission => new { permission.RoleName, permission.MenuId });
                entity.Property(permission => permission.RoleName).HasMaxLength(50);
                entity.HasOne(permission => permission.Menu)
                    .WithMany(menu => menu.RolePermissions)
                    .HasForeignKey(permission => permission.MenuId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ReservationRoom>()
                .HasOne(x => x.Booking)
                .WithMany(x => x.ReservationRooms)
                .HasForeignKey(x => x.BookingId);

            modelBuilder.Entity<ReservationRoom>()
                .HasOne(x => x.Room)
                .WithMany()
                .HasForeignKey(x => x.RoomId);

            modelBuilder.Entity<BookingDueTransfer>(entity =>
            {
                entity.Property(transfer => transfer.Amount).HasPrecision(12, 2);
                entity.Property(transfer => transfer.Remarks).HasMaxLength(500);
                entity.HasOne(transfer => transfer.Hotel)
                    .WithMany()
                    .HasForeignKey(transfer => transfer.HotelId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(transfer => transfer.SourceBooking)
                    .WithMany()
                    .HasForeignKey(transfer => transfer.SourceBookingId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(transfer => transfer.TargetBooking)
                    .WithMany()
                    .HasForeignKey(transfer => transfer.TargetBookingId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            // modelBuilder.Entity<Reservation>(entity =>
            // {
            //     entity.Property(r => r.TotalAmount).HasPrecision(12, 2);
            //     entity.Property(r => r.Notes).HasMaxLength(500);
            //     entity.HasOne(r => r.Guest)
            //         .WithMany(g => g.Reservations)
            //         .HasForeignKey(r => r.GuestId)
            //         .OnDelete(DeleteBehavior.Restrict);

            //     entity.HasOne(r => r.Room)
            //         .WithMany(room => room.Reservations)
            //         .HasForeignKey(r => r.RoomId)
            //         .OnDelete(DeleteBehavior.Restrict);
            // });

            modelBuilder.Entity<Employee>(entity =>
            {
                entity.Property(e => e.FirstName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.LastName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Email).HasMaxLength(150);
                entity.Property(e => e.Phone).HasMaxLength(50);
                entity.Property(e => e.Salary).HasPrecision(12, 2);
                entity.HasOne(e => e.Hotel)
                    .WithMany(h => h.Employees)
                    .HasForeignKey(e => e.HotelId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<MenuItem>(entity =>
            {
                entity.Property(m => m.Name).IsRequired().HasMaxLength(150);
                entity.Property(m => m.Description).HasMaxLength(500);
                entity.Property(m => m.Price).HasPrecision(12, 2);
                entity.Property(m => m.IsAvailable).HasDefaultValue(true);
                entity.Property(m => m.Category).HasConversion<string>().HasMaxLength(50);
            });

            modelBuilder.Entity<Order>(entity =>
            {
                entity.Property(o => o.TotalAmount)
                .HasPrecision(12, 2);

                entity.HasOne(o => o.Booking)
                .WithMany()
                .HasForeignKey(o => o.BookingId)
                .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(o => o.Guest)
                .WithMany()
                .HasForeignKey(o => o.GuestId)
                .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<OrderItem>(entity =>
            {
                entity.Property(oi => oi.Quantity).IsRequired();
                entity.Property(oi => oi.UnitPrice).HasPrecision(12, 2);
                entity.Property(oi => oi.TotalPrice).HasPrecision(12, 2);
                entity.HasOne(oi => oi.Order)
                    .WithMany(o => o.OrderItems)
                    .HasForeignKey(oi => oi.OrderId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(oi => oi.MenuItem)
                    .WithMany(m => m.OrderItems)
                    .HasForeignKey(oi => oi.MenuItemId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Invoice>(entity =>
            {
                entity.Property(i => i.Subtotal).HasPrecision(12, 2);
                entity.Property(i => i.Tax).HasPrecision(12, 2);
                entity.Property(i => i.Total).HasPrecision(12, 2);
                entity.Property(i => i.PaymentStatus).HasConversion<string>().HasMaxLength(50);

                entity.HasOne(i => i.Booking)
                    .WithMany(b => b.Invoices)
                    .HasForeignKey(i => i.BookingId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(i => i.Order)
                    .WithOne(o => o.Invoice)
                    .HasForeignKey<Invoice>(i => i.OrderId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<InventoryItem>(entity =>
            {
                entity.Property(i => i.Name).IsRequired().HasMaxLength(150);
                entity.Property(i => i.Category).HasMaxLength(100);
                entity.Property(i => i.QuantityOnHand).HasPrecision(12, 2);
                entity.Property(i => i.ReorderLevel).HasPrecision(12, 2);
                entity.Property(i => i.CostPrice).HasPrecision(12, 2);
                entity.Property(i => i.Unit).HasConversion<string>().HasMaxLength(50);
            });

            modelBuilder.Entity<Payment>(entity =>
            {
                entity.Property(p => p.Amount).HasPrecision(12, 2);
                entity.Property(p => p.ReceiptNo).HasMaxLength(100);

                entity.HasOne(p => p.Booking)
                    .WithMany(b => b.Payments)
                    .HasForeignKey(p => p.BookingId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(p => p.Invoice)
                    .WithMany(i => i.Payments)
                    .HasForeignKey(p => p.InvoiceId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<Guest>(entity =>
            {
                entity.Property(g => g.Gstin).HasMaxLength(20);
                entity.HasIndex(g => new { g.HotelId, g.Phone })
                    .IsUnique()
                    .HasFilter("\"Phone\" <> '' AND \"Phone\" !~ '^0+$'");
            });

            // 2. Add properties mappings within OnModelCreating()
            modelBuilder.Entity<BedType>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.BedName).IsRequired().HasMaxLength(100);
            });

            modelBuilder.Entity<BookingType>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.TypeName).IsRequired().HasMaxLength(100);
            });

            modelBuilder.Entity<BookingSource>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.SourceName).IsRequired().HasMaxLength(100);
            });

            modelBuilder.Entity<BookingReferenceOption>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.ReferenceName).IsRequired().HasMaxLength(100);
            });

            modelBuilder.Entity<GuestTitle>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.TitleName).IsRequired().HasMaxLength(30);
            });

            // 2. Add these model mapping configurations inside OnModelCreating()
            modelBuilder.Entity<Complementary>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.ItemName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.Description).HasMaxLength(500);
            });

            modelBuilder.Entity<FloorPlan>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.FloorName).IsRequired().HasMaxLength(100);
                entity.Property(e => e.Remarks).HasMaxLength(500);
            });

            // ==========================================================
            // 🆕 নতুন টেবিলগুলোর ডাটাবেজ কলাম কনফিগারেশন (Fluent API)
            // ==========================================================
            modelBuilder.Entity<Tax>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.TaxName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.TaxCode).IsRequired().HasMaxLength(50);
                entity.Property(e => e.TaxRate).HasColumnType("decimal(18,2)");
            });

            modelBuilder.Entity<Promocode>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
                entity.Property(e => e.DiscountType).IsRequired().HasMaxLength(50);
                entity.Property(e => e.DiscountValue).HasColumnType("decimal(18,2)");
                entity.Property(e => e.MinimumBookingAmount).HasColumnType("decimal(18,2)");
            });

            modelBuilder.Entity<CancellationPolicy>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.PolicyName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.ChargePercentage).HasColumnType("decimal(18,2)");
                entity.Property(e => e.Description).HasMaxLength(1000);
            });

            modelBuilder.Entity<Amenity>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.AmenityName).IsRequired().HasMaxLength(150);
                entity.Property(e => e.IconClass).HasMaxLength(100);
                entity.Property(e => e.Description).HasMaxLength(500);

                // Refund Amount এর জন্য ডেসিমেল টাইপ ফিক্স করা
                modelBuilder.Entity<RefundRecord>()
                    .Property(r => r.RefundAmount)
                    .HasColumnType("decimal(18,2)");
            });
            // Add inside OnModelCreating inside your AppDbContext framework layout config[cite: 13]

        }
    }
}
