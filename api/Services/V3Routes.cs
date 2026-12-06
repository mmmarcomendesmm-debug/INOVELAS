using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace InovElas;

public static class V3Routes {
 public static readonly string[] Genders={"feminino","masculino","outro","nao_informado"};
 public static bool SafeMediaUrl(string? value) {
  if(string.IsNullOrEmpty(value))return true;
  if(value.Length>2048)return false;
  if((value.StartsWith("/uploads/")||value.StartsWith("/demo/"))&&!value.Contains("..")&&!value.Contains('\\')&&!value.Contains('?')&&!value.Contains('#'))return true;
  return Uri.TryCreate(value,UriKind.Absolute,out var url)&&url.Scheme==Uri.UriSchemeHttps&&string.IsNullOrEmpty(url.UserInfo);
 }
 public static bool ValidStaff(string? name,string? gender,string? image,string? biography)=>!string.IsNullOrWhiteSpace(name)&&name.Trim().Length is >=2 and <=200&&(gender==null||Genders.Contains(gender))&&SafeMediaUrl(image)&&(biography?.Length??0)<=4000;
 public static void Map(WebApplication app,RouteGroupBuilder auth,string uploadRoot,string privateRoot) {
  app.MapGet("/api/companies/{id:guid}/team",async(Guid id,AppDb db)=>{
   if(!await db.Companies.AnyAsync(x=>x.Id==id&&x.IsPublished))return Results.NotFound();
   return Results.Ok(await db.Staff.AsNoTracking().Where(x=>x.CompanyId==id&&x.Active).OrderBy(x=>x.Name).ToListAsync());
  }).RequireRateLimiting("public");
  app.MapGet("/api/companies/{id:guid}/portfolio",async(Guid id,AppDb db)=>{
   if(!await db.Companies.AnyAsync(x=>x.Id==id&&x.IsPublished))return Results.NotFound();
   return Results.Ok(await db.Portfolio.AsNoTracking().Where(x=>x.CompanyId==id).OrderByDescending(x=>x.CreatedAt).ToListAsync());
  }).RequireRateLimiting("public");
  auth.MapPut("/seller/team/{id:guid}",async(Guid id,StaffUpdate input,ClaimsPrincipal user,AppDb db)=>{
   var staff=await db.Staff.FindAsync(id);if(staff==null)return Results.NotFound();
   var company=await db.Companies.FindAsync(staff.CompanyId);if(company==null||!Security.Owns(user,company))return Results.Forbid();
   if(!ValidStaff(input.Name,input.Gender,input.ImageUrl,input.Biography)||!new[]{"available","busy"}.Contains(input.Availability??"available"))return Results.BadRequest(new{error="Informe nome, gênero e dados válidos do profissional"});
   staff.Name=input.Name.Trim();staff.Title=(input.Title??"").Trim();staff.Relationship=(input.Relationship??"").Trim();staff.Skills=(input.Skills??"").Trim();staff.Gender=input.Gender??"nao_informado";staff.ImageUrl=input.ImageUrl??"";staff.Biography=input.Biography??"";staff.Availability=input.Availability??"available";
   await db.SaveChangesAsync();return Results.Ok(staff);
  });
  auth.MapGet("/seller/portfolio",async(Guid companyId,ClaimsPrincipal user,AppDb db)=>{
   var company=await db.Companies.FindAsync(companyId);if(company==null)return Results.NotFound();if(!Security.Owns(user,company))return Results.Forbid();
   return Results.Ok(await db.Portfolio.AsNoTracking().Where(x=>x.CompanyId==companyId).OrderByDescending(x=>x.CreatedAt).ToListAsync());
  });
  auth.MapPost("/seller/portfolio",async(PortfolioInput input,ClaimsPrincipal user,AppDb db)=>{
   var company=await db.Companies.FindAsync(input.CompanyId);if(company==null)return Results.NotFound();if(!Security.Owns(user,company))return Results.Forbid();
   if(!ValidPortfolio(input))return Results.BadRequest(new{error="Informe título, mídia válida e descrição de até 4000 caracteres"});
   if(input.StaffMemberId!=null&&!await db.Staff.AnyAsync(x=>x.Id==input.StaffMemberId&&x.CompanyId==company.Id&&x.Active))return Results.BadRequest(new{error="Profissional não pertence à equipe ativa"});
   var item=new PortfolioItem{CompanyId=company.Id,StaffMemberId=input.StaffMemberId,Title=input.Title.Trim(),Description=(input.Description??"").Trim(),MediaType=input.MediaType,MediaUrl=input.MediaUrl};
   db.Portfolio.Add(item);await db.SaveChangesAsync();return Results.Ok(item);
  });
  auth.MapPut("/seller/portfolio/{id:guid}",async(Guid id,PortfolioInput input,ClaimsPrincipal user,AppDb db)=>{
   var item=await db.Portfolio.FindAsync(id);if(item==null)return Results.NotFound();var company=await db.Companies.FindAsync(item.CompanyId);if(company==null||!Security.Owns(user,company))return Results.Forbid();
   if(input.CompanyId!=item.CompanyId||!ValidPortfolio(input))return Results.BadRequest();
   if(input.StaffMemberId!=null&&!await db.Staff.AnyAsync(x=>x.Id==input.StaffMemberId&&x.CompanyId==company.Id&&x.Active))return Results.BadRequest(new{error="Profissional não pertence à equipe ativa"});
   item.StaffMemberId=input.StaffMemberId;item.Title=input.Title.Trim();item.Description=(input.Description??"").Trim();item.MediaType=input.MediaType;item.MediaUrl=input.MediaUrl;await db.SaveChangesAsync();return Results.Ok(item);
  });
  auth.MapDelete("/seller/portfolio/{id:guid}",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
   var item=await db.Portfolio.FindAsync(id);if(item==null)return Results.NotFound();var company=await db.Companies.FindAsync(item.CompanyId);if(company==null||!Security.Owns(user,company))return Results.Forbid();
   db.Portfolio.Remove(item);await db.SaveChangesAsync();return Results.NoContent();
  });
  auth.MapPost("/uploads/image",async(HttpRequest request,ClaimsPrincipal user,AppDb db)=>await UploadMedia(request,user,db,uploadRoot,false)).DisableAntiforgery().RequireRateLimiting("public");
  auth.MapPost("/uploads/media",async(HttpRequest request,ClaimsPrincipal user,AppDb db)=>await UploadMedia(request,user,db,uploadRoot,true)).DisableAntiforgery().RequireRateLimiting("public");

  auth.MapGet("/orders/{id:guid}/demo-payment-code",async(Guid id,ClaimsPrincipal user,AppDb db,IConfiguration cfg,HttpResponse response)=>{
   if(!DemoData.Enabled(cfg))return Results.NotFound();
   var order=await db.Orders.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);if(order==null)return Results.NotFound();
   var company=await db.Companies.FindAsync(order.CompanyId);
   if(order.BuyerId!=user.UserId()&&(company==null||!Security.Owns(user,company)))return Results.Forbid();
   if(!order.IsDemo||order.PaymentMethod!="demo"||company==null||!company.IsDemo||DemoPayments.Normalize(order.DemoPaymentMethod)!="pix")return Results.BadRequest(new{error="QR Code demonstrativo disponível somente para pedidos com Pix de teste"});
   if(order.Status=="cancelled"||order.Status=="payment_failed")return Results.BadRequest(new{error="Pedido encerrado: QR Code indisponível"});
   response.Headers.CacheControl="private, no-store";
   return Results.Ok(new{order.Id,order.Total,order.Status,isDemo=true,paymentMethod="pix",code=DemoPayments.Code(order),notice="QR Code de demonstração. Não é um Pix bancário e não movimenta dinheiro."});
  });

  auth.MapPost("/orders/{id:guid}/simulate-payment",async(Guid id,ClaimsPrincipal user,AppDb db,IConfiguration cfg)=>{
   if(!DemoData.Enabled(cfg))return Results.NotFound();
   await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
   await LockOrderAsync(db,id);
   var order=await db.Orders.FirstOrDefaultAsync(x=>x.Id==id);if(order==null)return Results.NotFound();if(order.BuyerId!=user.UserId())return Results.Forbid();
   var company=await db.Companies.FindAsync(order.CompanyId);
   if(!order.IsDemo||order.PaymentMethod!="demo"||company==null||!company.IsDemo)return Results.BadRequest(new{error="Somente pedidos fictícios aceitam simulação"});
   if(!CanSubmitReceipt(order))return Results.BadRequest(new{error="Pedido indisponível para novo comprovante"});
   if(order.PaymentReceiptId!=null)return Results.Ok(new{order.Id,order.PaymentEvidenceStatus,order.PaymentReceiptId,order.PaymentReceiptName,message="Comprovante demonstrativo já enviado; aguarde a responsável"});
   var proofId=Guid.NewGuid();var filePath=Path.Combine(privateRoot,proofId.ToString("N"));
   var receipt=$"INOV ELAS - COMPROVANTE FICTÍCIO\nSIMULAÇÃO SEM VALOR FINANCEIRO OU FISCAL\n\nPedido: {order.Id}\nNegócio fictício: {company.Name}\nForma escolhida: {DemoPayments.Label(order.DemoPaymentMethod)}\nValor demonstrativo: R$ {order.Total.ToString("F2",System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))}\nData: {DateTime.UtcNow:O}\n\nNenhuma transferência, PIX ou cobrança real foi executada.\nEste arquivo demonstra o envio de um comprovante.\nA responsável ainda precisa confirmar o recebimento simulado no painel.\n";
   await File.WriteAllTextAsync(filePath,receipt,Encoding.UTF8);
   try{order.PaymentReceiptId=proofId;order.PaymentReceiptName="comprovante-simulado-inovelas.txt";order.PaymentReceiptContentType="text/plain; charset=utf-8";order.PaymentReceiptUploadedAt=DateTime.UtcNow;order.PaymentEvidenceStatus="submitted";await db.SaveChangesAsync();await tx.CommitAsync();}
   catch{File.Delete(filePath);throw;}
   return Results.Ok(new{order.Id,order.Status,order.PaymentEvidenceStatus,order.PaymentReceiptId,order.PaymentReceiptName,message="Simulação registrada. Nenhum valor movimentado; aguardando confirmação da prestadora."});
  });
  auth.MapPost("/orders/{id:guid}/receipt",async(Guid id,HttpRequest request,ClaimsPrincipal user,AppDb db)=>{
   if(!request.HasFormContentType)return Results.BadRequest(new{error="Envie o comprovante como arquivo"});
   var form=await request.ReadFormAsync();var file=form.Files.GetFile("file");
   if(file==null||file.Length is <1 or >5*1024*1024)return Results.BadRequest(new{error="Comprovante deve ter até 5 MB"});
   var info=await InspectAsync(file,false,true);if(info==null)return Results.BadRequest(new{error="Comprovante deve ser PDF, JPG, PNG ou WebP válido"});
   await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
   await LockOrderAsync(db,id);
   var order=await db.Orders.FirstOrDefaultAsync(x=>x.Id==id);if(order==null)return Results.NotFound();if(order.BuyerId!=user.UserId())return Results.Forbid();
   if(order.PaymentMethod!="demo"&&order.PaymentMethod!="offline")return Results.BadRequest(new{error="Pagamentos PIX integrados são conciliados diretamente com o provedor"});
   if(!CanSubmitReceipt(order))return Results.BadRequest(new{error="Pedido já pago, encerrado ou indisponível"});
   var proofId=Guid.NewGuid();var path=Path.Combine(privateRoot,proofId.ToString("N"));var old=order.PaymentReceiptId;
   await using(var stream=File.Create(path))await file.CopyToAsync(stream);
   try{order.PaymentReceiptId=proofId;order.PaymentReceiptName=(order.IsDemo?"DEMONSTRACAO-":"")+Path.GetFileName(file.FileName).Replace('\r','_').Replace('\n','_');if(order.PaymentReceiptName.Length>240)order.PaymentReceiptName=order.PaymentReceiptName[..240];order.PaymentReceiptContentType=info.Value.ContentType;order.PaymentReceiptUploadedAt=DateTime.UtcNow;order.PaymentEvidenceStatus="submitted";await db.SaveChangesAsync();await tx.CommitAsync();}
   catch{File.Delete(path);throw;}
   if(old.HasValue){try{File.Delete(Path.Combine(privateRoot,old.Value.ToString("N")));}catch(IOException){}}
   return Results.Ok(new{order.Id,order.PaymentReceiptId,order.PaymentReceiptName,order.PaymentReceiptUploadedAt,order.PaymentEvidenceStatus,message="Comprovante recebido para conferência. O pagamento ainda não está confirmado."});
  }).DisableAntiforgery().RequireRateLimiting("public");
  auth.MapGet("/orders/{id:guid}/receipt",async(Guid id,HttpResponse response,ClaimsPrincipal user,AppDb db)=>{
   var order=await db.Orders.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);if(order==null)return Results.NotFound();
   var company=await db.Companies.FindAsync(order.CompanyId);if(order.BuyerId!=user.UserId()&&(company==null||!Security.Owns(user,company)))return Results.Forbid();
   if(order.PaymentReceiptId==null)return Results.NotFound(new{error="Nenhum comprovante enviado"});
   var path=Path.Combine(privateRoot,order.PaymentReceiptId.Value.ToString("N"));if(!File.Exists(path))return Results.NotFound(new{error="Arquivo de comprovante indisponível"});
   response.Headers.CacheControl="private, no-store";response.Headers.XContentTypeOptions="nosniff";
   return Results.File(path,order.PaymentReceiptContentType,order.PaymentReceiptName,enableRangeProcessing:false);
  });
 }
 public static Task LockCompanyAsync(AppDb db,Guid id)=>LockRowAsync(db,"Companies",id);
 public static async Task LockOrderAsync(AppDb db,Guid id) {
  var companyId=await db.Orders.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.CompanyId).FirstOrDefaultAsync();
  if(companyId!=Guid.Empty)await LockCompanyAsync(db,companyId);
  await LockRowAsync(db,"Orders",id);
 }
 public static async Task LockListingAsync(AppDb db,Guid id) {
  var companyId=await db.Listings.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.CompanyId).FirstOrDefaultAsync();
  if(companyId!=Guid.Empty)await LockCompanyAsync(db,companyId);
  await LockRowAsync(db,"Listings",id);
 }
 public static async Task LockAppointmentAsync(AppDb db,Guid id) {
  var item=await db.Appointments.AsNoTracking().Where(x=>x.Id==id).Select(x=>new{x.CompanyId,x.OrderId}).FirstOrDefaultAsync();
  if(item==null)return;
  // All checkout, receipt, payment and cancellation operations take locks in the
  // same order: company, order/listing, appointment. ReadCommitted releases the
  // initial lookup lock before taking the company lock, avoiding lock inversion.
  await LockCompanyAsync(db,item.CompanyId);
  if(item.OrderId.HasValue)await LockRowAsync(db,"Orders",item.OrderId.Value);
  await LockRowAsync(db,"Appointments",id);
 }
 private static async Task LockRowAsync(AppDb db,string table,Guid id) {
  // Table is selected only by the fixed wrappers above; ID is always parameterized.
  await using var command=db.Database.GetDbConnection().CreateCommand();
  command.Transaction=db.Database.CurrentTransaction!.GetDbTransaction();
  command.CommandText=$"SELECT `Id` FROM `{table}` WHERE `Id`=@id FOR UPDATE";
  var parameter=command.CreateParameter();parameter.ParameterName="@id";parameter.Value=id.ToString();command.Parameters.Add(parameter);
  await command.ExecuteScalarAsync();
 }
 private static bool CanSubmitReceipt(CustomerOrder order)=>order.PaidAt==null&&(order.Status=="pending"||order.Status=="confirmed");
 private static bool ValidPortfolio(PortfolioInput input)=>!string.IsNullOrWhiteSpace(input.Title)&&input.Title.Trim().Length is >=2 and <=200&&(input.Description?.Length??0)<=4000&&new[]{"image","video"}.Contains(input.MediaType)&&!string.IsNullOrWhiteSpace(input.MediaUrl)&&SafeMediaUrl(input.MediaUrl);
 private static async Task<IResult> UploadMedia(HttpRequest request,ClaimsPrincipal user,AppDb db,string uploadRoot,bool allowVideo) {
  if(!request.HasFormContentType)return Results.BadRequest(new{error="Selecione um arquivo"});
  var form=await request.ReadFormAsync();var file=form.Files.GetFile("file");
  if(file==null||file.Length<1||file.Length>(allowVideo?30:5)*1024*1024)return Results.BadRequest(new{error="Imagem até 5 MB; vídeo até 30 MB"});
  var info=await InspectAsync(file,allowVideo,false);if(info==null)return Results.BadRequest(new{error=allowVideo?"Envie JPG, PNG, WebP, MP4 ou WebM válido":"Envie uma imagem JPG, PNG ou WebP válida"});
  if(info.Value.MediaType=="video"&&!user.IsInRole("entrepreneur")&&!user.IsAdmin()&&!await db.Companies.AnyAsync(c=>c.OwnerId==user.UserId()))return Results.Forbid();
  if(info.Value.MediaType=="image"&&file.Length>5*1024*1024)return Results.BadRequest(new{error="Imagem deve ter no máximo 5 MB"});
  var filename=Guid.NewGuid().ToString("N")+info.Value.Extension;
  await using(var stream=File.Create(Path.Combine(uploadRoot,filename)))await file.CopyToAsync(stream);
  return Results.Ok(new{url="/uploads/"+filename,mediaType=info.Value.MediaType});
 }
 private static async Task<(string Extension,string ContentType,string MediaType)?> InspectAsync(IFormFile file,bool allowVideo,bool allowPdf) {
  var header=new byte[16];await using var stream=file.OpenReadStream();var count=await stream.ReadAsync(header);
  var type=file.ContentType.ToLowerInvariant();
  if(type=="image/jpeg"&&count>=3&&header[0]==255&&header[1]==216&&header[2]==255)return(".jpg","image/jpeg","image");
  if(type=="image/png"&&count>=8&&header.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))return(".png","image/png","image");
  if(type=="image/webp"&&count>=12&&Encoding.ASCII.GetString(header,0,4)=="RIFF"&&Encoding.ASCII.GetString(header,8,4)=="WEBP")return(".webp","image/webp","image");
  if(allowVideo&&type=="video/mp4"&&count>=12&&Encoding.ASCII.GetString(header,4,4)=="ftyp")return(".mp4","video/mp4","video");
  if(allowVideo&&type=="video/webm"&&count>=4&&header.AsSpan(0,4).SequenceEqual(new byte[]{26,69,223,163}))return(".webm","video/webm","video");
  if(allowPdf&&type=="application/pdf"&&count>=5&&Encoding.ASCII.GetString(header,0,5)=="%PDF-")return(".pdf","application/pdf","document");
  return null;
 }
 public record StaffUpdate(string Name,string? Title,string? Relationship,string? Skills,string? Gender,string? ImageUrl,string? Biography,string? Availability);
 public record PortfolioInput(Guid CompanyId,Guid? StaffMemberId,string Title,string? Description,string MediaType,string MediaUrl);
}
