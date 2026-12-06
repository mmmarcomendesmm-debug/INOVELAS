using Microsoft.EntityFrameworkCore;
namespace InovElas;

public static class V3Schema {
 public static async Task<IAsyncDisposable> LockBootstrapAsync(AppDb db) {
  await db.Database.OpenConnectionAsync();
  try {
   await using var command=db.Database.GetDbConnection().CreateCommand();
   command.CommandText="SELECT GET_LOCK(CONCAT('inovelas-bootstrap:',DATABASE()),60)";
   command.CommandTimeout=65;
   if(Convert.ToInt32(await command.ExecuteScalarAsync())!=1)throw new InvalidOperationException("Outra instância está atualizando o banco. Tente iniciar novamente após a conclusão.");
   return new BootstrapLock(db);
  }catch{await db.Database.CloseConnectionAsync();throw;}
 }
 private sealed class BootstrapLock(AppDb db):IAsyncDisposable {
  public async ValueTask DisposeAsync() {
   try{
    await using var command=db.Database.GetDbConnection().CreateCommand();
    command.CommandText="SELECT RELEASE_LOCK(CONCAT('inovelas-bootstrap:',DATABASE()))";
    await command.ExecuteScalarAsync();
   }finally{await db.Database.CloseConnectionAsync();}
  }
 }
 public static async Task EnsureAsync(AppDb db) {
  var columns=new (string Table,string Name,string Definition)[]{
   ("Users","Username","varchar(64) NULL"),("Users","IsDemo","tinyint(1) NOT NULL DEFAULT 0"),
   ("Companies","OperatorName","varchar(256) NOT NULL DEFAULT ''"),("Companies","IsDemo","tinyint(1) NOT NULL DEFAULT 0"),
   ("Staff","Gender","varchar(32) NOT NULL DEFAULT 'nao_informado'"),("Staff","ImageUrl","varchar(2048) NOT NULL DEFAULT ''"),("Staff","Biography","varchar(4000) NOT NULL DEFAULT ''"),
   ("Orders","IsDemo","tinyint(1) NOT NULL DEFAULT 0"),("Orders","PaymentReceiptId","char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL"),
   ("Orders","PaymentReceiptName","varchar(255) NOT NULL DEFAULT ''"),("Orders","PaymentReceiptContentType","varchar(128) NOT NULL DEFAULT ''"),
   ("Orders","PaymentReceiptUploadedAt","datetime(6) NULL"),("Orders","PaymentEvidenceStatus","varchar(24) NOT NULL DEFAULT 'none'"),
   ("Orders","DemoPaymentMethod","varchar(32) NOT NULL DEFAULT ''")
  };
  foreach(var column in columns) {
   var exists=await db.Database.SqlQueryRaw<long>("SELECT COUNT(*) AS `Value` FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME={0} AND COLUMN_NAME={1}",column.Table,column.Name).SingleAsync();
   // Identifiers and DDL are fixed constants above; none comes from request data.
#pragma warning disable EF1002
   if(exists==0)await db.Database.ExecuteSqlRawAsync($"ALTER TABLE `{column.Table}` ADD COLUMN `{column.Name}` {column.Definition}");
#pragma warning restore EF1002
  }
  var hasUsernameIndex=await db.Database.SqlQueryRaw<long>("SELECT COUNT(*) AS `Value` FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='Users' AND INDEX_NAME='IX_Users_Username'").SingleAsync();
  if(hasUsernameIndex==0)await db.Database.ExecuteSqlRawAsync("CREATE UNIQUE INDEX `IX_Users_Username` ON `Users` (`Username`)");
  await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS `Portfolio` (
   `Id` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
   `CompanyId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
   `StaffMemberId` char(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
   `Title` longtext NOT NULL,`Description` longtext NOT NULL,`MediaType` longtext NOT NULL,`MediaUrl` longtext NOT NULL,`CreatedAt` datetime(6) NOT NULL,
   PRIMARY KEY (`Id`),KEY `IX_Portfolio_CompanyId` (`CompanyId`)
  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;");
  await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS `DemoSeedVersions` (`Version` varchar(64) NOT NULL,`CreatedAt` datetime(6) NOT NULL,PRIMARY KEY (`Version`)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;");
 }
}
