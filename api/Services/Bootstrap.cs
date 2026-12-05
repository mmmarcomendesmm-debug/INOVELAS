using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace InovElas;
public static class Bootstrap {
 public static async Task InitializeAsync(WebApplication app){
  using var scope=app.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AppDb>();
  var log=scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Bootstrap");
  // First deployment: create schema from entity model; for later schema changes use controlled migrations.
  for(var attempt=1;attempt<=15;attempt++){
   try{await db.Database.EnsureCreatedAsync();break;}catch(Exception) when(attempt<15){log.LogWarning("Banco ainda não disponível (tentativa {N})",attempt);await Task.Delay(TimeSpan.FromSeconds(3));}
  }
  // Serialize schema evolution and seed across replicas. The connection remains
  // open so this MySQL advisory lock also protects DDL's implicit commits.
  await using var bootstrapLock=await V3Schema.LockBootstrapAsync(db);
  // Compatibilidade com um banco existente gerado pela versão anterior, sem apagar registros.
  // A entidade de Favoritos foi adicionada depois da implantação inicial.
  await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS `CustomerFavorites` (
    `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `UserId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `CompanyId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`), UNIQUE KEY `IX_CustomerFavorites_UserId_CompanyId` (`UserId`,`CompanyId`)
  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;");
  // Evolução segura do banco quando a aplicação já tinha sido implantada antes desta versão.
  var hasOrderId=await db.Database.SqlQueryRaw<long>(@"SELECT COUNT(*) AS `Value` FROM information_schema.COLUMNS
     WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='Appointments' AND COLUMN_NAME='OrderId'").SingleAsync();
  if(hasOrderId==0)await db.Database.ExecuteSqlRawAsync(@"ALTER TABLE `Appointments` ADD COLUMN `OrderId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL");
  await V3Schema.EnsureAsync(db);
  var cfg=scope.ServiceProvider.GetRequiredService<IConfiguration>();
  string? adminMail=cfg["Admin:Email"]?.Trim().ToLowerInvariant(),adminPwd=cfg["Admin:Password"];
  if(!string.IsNullOrWhiteSpace(adminMail)&&!string.IsNullOrWhiteSpace(adminPwd)&&!await db.Users.IgnoreQueryFilters().AnyAsync(x=>x.Email==adminMail)){
   if(adminPwd.Length<12) throw new InvalidOperationException("Senha inicial do admin deve ter ao menos 12 caracteres");
   db.Users.Add(new AppUser{Name="Administração INOV ELAS",Email=adminMail,PasswordHash=Security.Hash(adminPwd),Role="admin"});
   await db.SaveChangesAsync();log.LogInformation("Conta administradora inicial criada");
  }
  await DemoData.SeedAsync(db,cfg,log);
  var file=Path.Combine(app.Environment.ContentRootPath,"Data","empresas_importacao.json");
  if(!File.Exists(file)){log.LogWarning("Arquivo de importação ausente");return;}
  var json=await File.ReadAllTextAsync(file);
  List<SeedCompany>? records;
  try{records=JsonSerializer.Deserialize<List<SeedCompany>>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true});}
  catch(JsonException){throw new CompanyImport.ValidationException("Arquivo de importação inválido.");}
  var result=await CompanyImport.ImportAsync(db,records);
  log.LogInformation("Importação concluída: {Received} recebidos, {Duplicates} repetidos, {Existing} existentes e {Imported} inseridos",
    result.Received,result.Duplicates,result.Existing,result.Imported);
 }
 public record SeedCompany(string Cnpj,string Nome,string Cnae,string Atividade,List<string> Secundarios,string Categoria,string Telefone,string Email,string Bairro,string Regiao,string Municipio,string Uf,string Cep,string Endereco,string Status_revisao,string Competencia,string Abertura,string Mei_status,string Registro_status);
}
