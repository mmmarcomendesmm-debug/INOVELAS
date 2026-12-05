using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace InovElas;

public static class DemoData {
 public const string Notice="Ambiente de demonstração: cadastros, portfólios, valores e pagamentos fictícios. Fotografias ilustrativas. Nenhum valor é movimentado na simulação.";
 public static bool Enabled(IConfiguration cfg)=>string.Equals(cfg["App:Environment"],"testes",StringComparison.OrdinalIgnoreCase)||cfg.GetValue<bool>("Demo:Enabled");
 private static Guid Id(string name)=>new(SHA256.HashData(Encoding.UTF8.GetBytes("inovelas-demo-v3/"+name))[..16]);
 public static async Task SeedAsync(AppDb db,IConfiguration cfg,ILogger log) {
  if(!Enabled(cfg))return;
  var path=Path.Combine(AppContext.BaseDirectory,"Data","demo-v3.json");
  if(!File.Exists(path))path=Path.Combine(Directory.GetCurrentDirectory(),"Data","demo-v3.json");
  if(!File.Exists(path))throw new InvalidOperationException("Dataset de demonstração V3 ausente.");
  var dataset=JsonSerializer.Deserialize<Dataset>(await File.ReadAllTextAsync(path),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidOperationException("Dataset inválido.");
  if(await db.Database.SqlQueryRaw<long>("SELECT COUNT(*) AS `Value` FROM `DemoSeedVersions` WHERE `Version`={0}",dataset.Version).SingleAsync()>0)return;
  if(dataset.Companies.Count!=10||dataset.Companies.Any(x=>x.Staff.Count!=5)||dataset.Customers.Count!=10||
    !dataset.Companies.Select(x=>x.Number).Order().SequenceEqual(Enumerable.Range(1,10))||
    !dataset.Customers.Select(x=>x.Number).Order().SequenceEqual(Enumerable.Range(1,10)))throw new InvalidOperationException("Quantidade ou numeração inválida no dataset V3.");
  await using var tx=await db.Database.BeginTransactionAsync();
  async Task<AppUser> EnsureUser(string username,string name,string role) {
   var id=Id("user/"+username);var user=await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(x=>x.Id==id);
   if(user!=null){
    if(!user.IsDemo||user.Username!=username||user.Role!=role)throw new InvalidOperationException("Identificador reservado de demonstração associado a outra conta: "+username);
    return user;
   }
   var email=username+"@demo.inovelas.invalid";
   if(await db.Users.IgnoreQueryFilters().AnyAsync(x=>x.Email==email||x.Username==username))throw new InvalidOperationException("Identificador de demonstração já utilizado por outra conta: "+username);
   user=new AppUser{Id=id,Username=username,Email=email,Name=name,Role=role,IsDemo=true,IsActive=true,PasswordHash=Security.Hash(username),TermsAcceptedAt=DateTime.UtcNow};
   db.Users.Add(user);return user;
  }
  await EnsureUser("admin","Administração da demonstração","admin");
  var buyers=new List<AppUser>();
  foreach(var customer in dataset.Customers)buyers.Add(await EnsureUser("usuario"+customer.Number,customer.Name,"customer"));
  foreach(var source in dataset.Companies) {
   var owner=await EnsureUser("prestadora"+source.Number,source.Manager,"entrepreneur");
   var companyId=Id("company/"+source.Number);
   var company=await db.Companies.IgnoreQueryFilters().FirstOrDefaultAsync(x=>x.Id==companyId);
   if(company!=null&&(!company.IsDemo||company.OwnerId!=owner.Id))throw new InvalidOperationException("Identificador reservado de demonstração associado a outra empresa.");
   if(company==null){
    // Identificador reservado, deliberadamente inválido como CNPJ, nunca usado em cobrança.
    company=new Company{Id=companyId,Cnpj=$"DEMO{source.Number:0000000000}",Name=source.Name,OperatorName=source.Manager,IsDemo=true,Cnae=source.Cnae,Activity=source.Category,Category=source.Category,Neighborhood=source.Neighborhood,Region=source.Neighborhood=="Vila do Conde"?"Vila do Conde":source.Neighborhood=="Vila dos Cabanos"?"Vila dos Cabanos":"Sede",Description=source.Description,ImageUrl=source.ImageUrl,OwnerId=owner.Id,OwnerStatus="claimed",ReviewStatus="approved",IsPublished=true,ContactEmail=owner.Email,ContactPhone="",ContactPublic=true,FullAddress="Endereço fictício para demonstração - Barcarena/PA",RegistrationStatus="DEMONSTRAÇÃO",MeiStatus="Não se aplica"};
    db.Companies.Add(company);
   }
   for(int index=0;index<source.Staff.Count;index++) {
    var person=source.Staff[index];var staffId=Id($"staff/{source.Number}/{index}");
    if(!await db.Staff.AnyAsync(x=>x.Id==staffId))db.Staff.Add(new StaffMember{Id=staffId,CompanyId=companyId,Name=person.Name,Title=person.Title,Relationship=person.Relationship,Skills=person.Service,Gender=person.Gender,ImageUrl=person.ImageUrl,Biography=person.Biography,Availability="available",Active=true});
    var listingId=Id($"listing/{source.Number}/{index}");
    if(!await db.Listings.AnyAsync(x=>x.Id==listingId))db.Listings.Add(new Listing{Id=listingId,CompanyId=companyId,Name=person.Service,Description=$"Exemplo fictício com {person.Name} ({person.Title.ToLowerInvariant()}). Preço demonstrativo por atendimento; materiais, deslocamento e detalhes combinados na conversa. Não representa uma oferta real.",Kind="service",Price=person.Price,ImageUrl=source.PortfolioUrl,Active=true});
    var portfolioId=Id($"portfolio/{source.Number}/{index}");
    if(!await db.Portfolio.AnyAsync(x=>x.Id==portfolioId))db.Portfolio.Add(new PortfolioItem{Id=portfolioId,CompanyId=companyId,StaffMemberId=staffId,Title=$"Exemplo de {person.Title.ToLowerInvariant()} - {person.Name}",Description=$"Portfólio fictício para conhecer o fluxo da plataforma: {person.Service.ToLowerInvariant()}. A fotografia é ilustrativa e não retrata um serviço executado por esta pessoa.",MediaType="image",MediaUrl=source.PortfolioUrl});
   }
   var buyer=buyers[source.Number-1];var conversationId=Id("conversation/"+source.Number);
   if(!await db.Conversations.AnyAsync(x=>x.Id==conversationId)){
    db.Conversations.Add(new Conversation{Id=conversationId,CompanyId=companyId,CustomerId=buyer.Id});
    db.Messages.AddRange(new ChatMessage{Id=Id("message/customer/"+source.Number),ConversationId=conversationId,SenderId=buyer.Id,Body="Olá! Esta é uma conversa fictícia para demonstração. Gostaria de conhecer os serviços, valores e a agenda da equipe.",CreatedAt=DateTime.UtcNow.AddMinutes(-15)},new ChatMessage{Id=Id("message/seller/"+source.Number),ConversationId=conversationId,SenderId=owner.Id,Body=$"Olá! Sou {source.Manager}, responsável pela {source.Name}. Você pode consultar a tabela de preços, conhecer os profissionais e solicitar um horário. Todos estes dados são de demonstração.",CreatedAt=DateTime.UtcNow.AddMinutes(-10)});
   }
  }
  await db.SaveChangesAsync();
  await db.Database.ExecuteSqlRawAsync("INSERT INTO `DemoSeedVersions` (`Version`,`CreatedAt`) VALUES ({0},{1})",dataset.Version,DateTime.UtcNow);
  await tx.CommitAsync();log.LogInformation("Demonstração V3 criada: 21 contas, 10 prestadoras, 50 profissionais, 50 ofertas, 50 portfólios e 10 conversas.");
 }
 public record Dataset(string Version,List<DemoCompany> Companies,List<DemoCustomer> Customers);
 public record DemoCustomer(int Number,string Name,string Email);
 public record DemoCompany(int Number,string Manager,string Name,string Category,string Cnae,string Neighborhood,string ImageUrl,string PortfolioUrl,string Description,List<DemoStaff> Staff);
 public record DemoStaff(string Name,string Gender,string Title,string Relationship,string ImageUrl,string Biography,string Service,decimal Price);
}
