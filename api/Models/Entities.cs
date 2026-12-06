using Microsoft.EntityFrameworkCore;
namespace InovElas;
public class AppUser {
 public Guid Id {get;set;}=Guid.NewGuid();public string Name {get;set;}="";
 public string? Username {get;set;} public bool IsDemo {get;set;}=false;
 public string Email {get;set;}=""; public string PasswordHash {get;set;}="";
 public string Role {get;set;}="customer"; public bool IsActive {get;set;}=true;
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;public DateTime? TermsAcceptedAt {get;set;}
}
public class Company {
 public string OperatorName {get;set;}=""; public bool IsDemo {get;set;}=false;
 public Guid Id {get;set;}=Guid.NewGuid(); public string Cnpj {get;set;}="";
 public string Name {get;set;}=""; public string Cnae {get;set;}="";
 public string Activity {get;set;}=""; public string OpenedAt {get;set;}=""; public string MeiStatus {get;set;}=""; public string RegistrationStatus {get;set;}=""; public string SecondaryCnaesJson {get;set;}="[]";
 public string Category {get;set;}=""; public string Region {get;set;}=""; public string Neighborhood {get;set;}="";
 public string City {get;set;}="Barcarena"; public string State {get;set;}="PA";
 public string Zip {get;set;}=""; public string FullAddress {get;set;}="";
 public string ContactEmail {get;set;}=""; public string ContactPhone {get;set;}="";
 public string Description {get;set;}=""; public string ImageUrl {get;set;}="";
 public string ReviewStatus {get;set;}="selected"; public string OwnerStatus {get;set;}="unclaimed";
 public Guid? OwnerId {get;set;}=null; public bool IsPublished {get;set;}=true;
 public bool ContactPublic {get;set;}=false;
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;public DateTime? ReviewedAt {get;set;}public Guid? ReviewedBy {get;set;}
}
public class CustomerFavorite {public Guid Id {get;set;}=Guid.NewGuid();public Guid UserId {get;set;}public Guid CompanyId {get;set;}public DateTime CreatedAt {get;set;}=DateTime.UtcNow;}
public class CompanyClaim {
 public Guid Id {get;set;}=Guid.NewGuid();public Guid CompanyId {get;set;}public Guid UserId {get;set;}
 public string Evidence {get;set;}="";public string Status {get;set;}="pending";
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;public DateTime? ReviewedAt {get;set;}public Guid? ReviewedBy {get;set;}
}
public class Listing {
 public Guid Id {get;set;}=Guid.NewGuid();public Guid CompanyId {get;set;}
 public string Name {get;set;}="";public string Description {get;set;}="";
 public string Kind {get;set;}="service";public decimal Price {get;set;}public int? Stock {get;set;}=null;
 public string ImageUrl {get;set;}="";public bool Active {get;set;}=true;
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
}
public class StaffMember {public string Gender {get;set;}="nao_informado";public string ImageUrl {get;set;}="";public string Biography {get;set;}="";public Guid Id {get;set;}=Guid.NewGuid();public Guid CompanyId {get;set;}public string Name {get;set;}="";public string Title {get;set;}="";public string Relationship {get;set;}="";public string Skills {get;set;}="";public string Availability {get;set;}="available";public bool Active {get;set;}=true;}
public class PortfolioItem {
 public Guid Id {get;set;}=Guid.NewGuid();public Guid CompanyId {get;set;}public Guid? StaffMemberId {get;set;}
 public string Title {get;set;}="";public string Description {get;set;}="";public string MediaType {get;set;}="image";public string MediaUrl {get;set;}="";
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
}
public class CustomerOrder {
 public bool IsDemo {get;set;}=false;
 public Guid? PaymentReceiptId {get;set;} public string PaymentReceiptName {get;set;}="";
 public string PaymentReceiptContentType {get;set;}="";public DateTime? PaymentReceiptUploadedAt {get;set;}
 public string PaymentEvidenceStatus {get;set;}="none";

 public Guid Id {get;set;}=Guid.NewGuid();public Guid BuyerId {get;set;}public Guid CompanyId {get;set;}
 public string Status {get;set;}="pending";public string PaymentMethod {get;set;}="offline";
 public string DemoPaymentMethod {get;set;}="";
 public decimal Total {get;set;}public string ExternalPaymentId {get;set;}="";
 public string PixCode {get;set;}=""; public string PixQrBase64 {get;set;}="";
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;public DateTime? PaidAt {get;set;}
    public Guid? PaymentConfirmedBy {get;set;}
 public List<OrderLine> Lines {get;set;}=new();
}
public class OrderLine {public Guid Id {get;set;}=Guid.NewGuid();public Guid CustomerOrderId {get;set;}public Guid ListingId {get;set;}public string Name {get;set;}="";public decimal UnitPrice {get;set;}public int Quantity {get;set;}}
public class Appointment {
 public Guid Id {get;set;}=Guid.NewGuid();public Guid CompanyId {get;set;} public Guid BuyerId {get;set;}
 public Guid? ListingId {get;set;}public Guid? OrderId {get;set;}public DateTime ScheduledAt {get;set;}
 public string Status {get;set;}="requested";public string Notes {get;set;}="";
 public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
}
public class Conversation {public Guid Id {get;set;}=Guid.NewGuid();public Guid CompanyId {get;set;}public Guid CustomerId {get;set;}public DateTime UpdatedAt {get;set;}=DateTime.UtcNow;}
public class ChatMessage {public Guid Id {get;set;}=Guid.NewGuid();public Guid ConversationId {get;set;}public Guid SenderId {get;set;}public string Body {get;set;}="";public DateTime CreatedAt {get;set;}=DateTime.UtcNow;}
public class CommunityPost {public Guid Id {get;set;}=Guid.NewGuid();public Guid UserId {get;set;}public string Title {get;set;}="";public string Body {get;set;}="";public DateTime CreatedAt {get;set;}=DateTime.UtcNow;}
public class PostLike {public Guid Id {get;set;}=Guid.NewGuid();public Guid PostId {get;set;}public Guid UserId {get;set;}}
public class PostComment {public Guid Id {get;set;}=Guid.NewGuid();public Guid PostId {get;set;}public Guid UserId {get;set;}public string Body {get;set;}="";public DateTime CreatedAt {get;set;}=DateTime.UtcNow;}
public class CompanyReview {public Guid Id {get;set;}=Guid.NewGuid();public Guid CompanyId {get;set;}public Guid UserId {get;set;}public int Stars {get;set;}public string Body {get;set;}="";public DateTime CreatedAt {get;set;}=DateTime.UtcNow;}
public class AppDb(DbContextOptions<AppDb> options,IConfiguration configuration,IHttpContextAccessor http):DbContext(options) {
 private bool DemoEnabled=>DemoData.Enabled(configuration);
 private bool DemoOnly=>http.HttpContext?.User.FindFirst("is_demo")?.Value=="true";
 public DbSet<AppUser> Users=>Set<AppUser>();public DbSet<Company> Companies=>Set<Company>();public DbSet<CompanyClaim> Claims=>Set<CompanyClaim>();
 public DbSet<PortfolioItem> Portfolio=>Set<PortfolioItem>();
 public DbSet<Listing> Listings=>Set<Listing>();public DbSet<CustomerFavorite> CustomerFavorites=>Set<CustomerFavorite>();public DbSet<StaffMember> Staff=>Set<StaffMember>();
 public DbSet<CustomerOrder> Orders=>Set<CustomerOrder>();public DbSet<OrderLine> OrderLines=>Set<OrderLine>();
 public DbSet<Appointment> Appointments=>Set<Appointment>();public DbSet<Conversation> Conversations=>Set<Conversation>();
 public DbSet<ChatMessage> Messages=>Set<ChatMessage>();public DbSet<CommunityPost> Posts=>Set<CommunityPost>();
 public DbSet<PostLike> Likes=>Set<PostLike>();public DbSet<PostComment> Comments=>Set<PostComment>();public DbSet<CompanyReview> Reviews=>Set<CompanyReview>();
 protected override void OnModelCreating(ModelBuilder b) {
  b.Entity<AppUser>().HasQueryFilter(x=>(DemoEnabled||!x.IsDemo)&&(!DemoOnly||x.IsDemo));
  b.Entity<Company>().HasQueryFilter(x=>(DemoEnabled||!x.IsDemo)&&(!DemoOnly||x.IsDemo));
  b.Entity<CustomerOrder>().HasQueryFilter(x=>(DemoEnabled||!x.IsDemo)&&(!DemoOnly||x.IsDemo));
  // Child records inherit company/account visibility even when demonstration is
  // disabled again after a deployment. A stale demo ID must not expose its media,
  // agenda, reviews or conversations through an otherwise public endpoint.
  b.Entity<Listing>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<StaffMember>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<PortfolioItem>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<Appointment>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<Conversation>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<ChatMessage>().HasQueryFilter(x=>Conversations.Any(c=>c.Id==x.ConversationId));
  b.Entity<CompanyClaim>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<CustomerFavorite>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<CompanyReview>().HasQueryFilter(x=>Companies.Any(c=>c.Id==x.CompanyId));
  b.Entity<CommunityPost>().HasQueryFilter(x=>Users.Any(u=>u.Id==x.UserId));
  b.Entity<PostLike>().HasQueryFilter(x=>Posts.Any(p=>p.Id==x.PostId));
  b.Entity<PostComment>().HasQueryFilter(x=>Posts.Any(p=>p.Id==x.PostId));
  b.Entity<AppUser>().HasIndex(x=>x.Username).IsUnique();b.Entity<AppUser>().Property(x=>x.Username).HasMaxLength(64);
  b.Entity<PortfolioItem>().HasIndex(x=>x.CompanyId);

  b.Entity<AppUser>().HasIndex(x=>x.Email).IsUnique(); b.Entity<AppUser>().Property(x=>x.Email).HasMaxLength(254);
  b.Entity<Company>().HasIndex(x=>x.Cnpj).IsUnique();b.Entity<Company>().HasIndex(x=>x.Category);b.Entity<Company>().HasIndex(x=>x.Name);
  b.Entity<Company>().Property(x=>x.Cnpj).HasMaxLength(14);b.Entity<Company>().Property(x=>x.Category).HasMaxLength(100);
  b.Entity<Company>().Property(x=>x.ReviewStatus).HasMaxLength(24);b.Entity<Company>().Property(x=>x.OwnerStatus).HasMaxLength(24);
  b.Entity<Company>().Property(x=>x.ContactEmail).HasMaxLength(254);
  b.Entity<CompanyClaim>().HasIndex(x=>new{x.CompanyId,x.UserId});
  b.Entity<CustomerFavorite>().HasIndex(x=>new{x.UserId,x.CompanyId}).IsUnique();
  b.Entity<Listing>().Property(x=>x.Price).HasPrecision(14,2);b.Entity<Listing>().HasIndex(x=>x.CompanyId);
  b.Entity<CustomerOrder>().Property(x=>x.Total).HasPrecision(14,2);b.Entity<CustomerOrder>().HasIndex(x=>x.BuyerId);
  b.Entity<CustomerOrder>().Property(x=>x.DemoPaymentMethod).HasMaxLength(32);
  b.Entity<OrderLine>().Property(x=>x.UnitPrice).HasPrecision(14,2);
  b.Entity<CustomerOrder>().HasMany(x=>x.Lines).WithOne().HasForeignKey(x=>x.CustomerOrderId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<Conversation>().HasIndex(x=>new{x.CompanyId,x.CustomerId}).IsUnique();
  b.Entity<PostLike>().HasIndex(x=>new{x.PostId,x.UserId}).IsUnique();
  b.Entity<CompanyReview>().HasIndex(x=>new{x.CompanyId,x.UserId}).IsUnique();
  b.Entity<Appointment>().HasIndex(x=>new{x.CompanyId,x.ScheduledAt});
 }
}
