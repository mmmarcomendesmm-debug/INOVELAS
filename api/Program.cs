using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using InovElas;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

var builder=WebApplication.CreateBuilder(args);
var cfg=builder.Configuration;
var connection=cfg.GetConnectionString("Default")??throw new InvalidOperationException("ConnectionStrings__Default ausente");
var jwtKey=cfg["Jwt:Key"]??"";
if(Encoding.UTF8.GetByteCount(jwtKey)<32)throw new InvalidOperationException("Configure Jwt__Key com pelo menos 32 caracteres aleatórios");
// An explicit version lets the bootstrap retry while a new MySQL service starts.
builder.Services.AddDbContext<AppDb>(o=>o.UseMySql(connection,new MySqlServerVersion(new Version(8,0,0))));
builder.Services.AddHttpClient();builder.Services.AddHttpContextAccessor();builder.Services.AddScoped<PixGateway>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{
 o.TokenValidationParameters=new TokenValidationParameters{
  ValidIssuer="inovelas",ValidAudience="inovelas-web",ValidateIssuer=true,ValidateAudience=true,
  ValidateIssuerSigningKey=true,IssuerSigningKey=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
  ValidateLifetime=true,ClockSkew=TimeSpan.FromSeconds(30)
 };
 o.Events=new JwtBearerEvents{OnTokenValidated=async context=>{
  var db=context.HttpContext.RequestServices.GetRequiredService<AppDb>();
  var identifier=context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
  if(!Guid.TryParse(identifier,out var id)){context.Fail("Conta inválida");return;}
  var account=await db.Users.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id&&x.IsActive);
  if(account==null||account.Role!=context.Principal!.FindFirstValue(ClaimTypes.Role)||
    account.IsDemo!=(context.Principal!.FindFirstValue("is_demo")=="true")||
    (account.IsDemo&&!DemoData.Enabled(cfg)))context.Fail("Conta indisponível");
 }};
});builder.Services.AddAuthorization();
builder.Services.AddCors(o=>o.AddPolicy("frontend",p=>p.WithOrigins(cfg["Frontend:Origin"]??"http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddRateLimiter(o=>{
 o.RejectionStatusCode=429;
 o.AddPolicy("auth",ctx=>RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=DemoData.Enabled(cfg)?180:12,Window=TimeSpan.FromMinutes(2),QueueLimit=0,AutoReplenishment=true}));
 o.AddPolicy("public",ctx=>RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=120,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true}));
});
builder.Services.Configure<FormOptions>(o=>o.MultipartBodyLengthLimit=31*1024*1024);
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=32*1024*1024);
builder.Services.AddEndpointsApiExplorer();builder.Services.AddSwaggerGen();
var app=builder.Build();
app.UseForwardedHeaders(new ForwardedHeadersOptions{ForwardedHeaders=Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor|Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto});
app.UseCors("frontend");app.UseRateLimiter();app.UseAuthentication();app.UseAuthorization();
var uploadRoot=cfg["Storage:UploadsPath"]??Path.Combine(app.Environment.ContentRootPath,"uploads");Directory.CreateDirectory(uploadRoot);
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(uploadRoot),RequestPath="/uploads"});
if(app.Environment.IsDevelopment()){app.UseSwagger();app.UseSwaggerUI();}
app.MapGet("/api/health",async(AppDb db)=>{
 var connected=await db.Database.CanConnectAsync();
 return Results.Json(new{status=connected?"ok":"unavailable",service="inovelas-api",version="3.1.0",environment=cfg["App:Environment"]??"production",commit=cfg["RAILWAY_GIT_COMMIT_SHA"],database=connected?"connected":"unavailable",timestamp=DateTime.UtcNow},statusCode:connected?200:503);
}).AllowAnonymous();
app.MapGet("/api/config",async(PixGateway gateway,AppDb db)=>{
 var demoEnabled=DemoData.Enabled(cfg);
 var providers=demoEnabled?await db.Companies.CountAsync(c=>c.IsDemo&&c.IsPublished):0;
 var professionals=demoEnabled?await db.Staff.CountAsync(s=>s.Active&&db.Companies.Any(c=>c.Id==s.CompanyId&&c.IsDemo&&c.IsPublished)):0;
 var customers=demoEnabled?await db.Users.CountAsync(u=>u.IsDemo&&u.IsActive&&u.Role=="customer"):0;
 var categories=demoEnabled?await db.Companies.Where(c=>c.IsDemo&&c.IsPublished).Select(c=>c.Category).Distinct().CountAsync():0;
 return Results.Ok(new{pixEnabled=gateway.Enabled,demoEnabled,demoNotice=demoEnabled?DemoData.Notice:null,demoStats=new{providers,professionals,customers,categories},paymentMode=demoEnabled?"demo":gateway.Enabled?"pix":"offline"});
}).AllowAnonymous();

// AUTENTICAÇÃO
app.MapPost("/api/auth/register",async (RegisterDto input,AppDb db,IConfiguration settings)=>{
 var email=(input.Email??"").Trim().ToLowerInvariant();
 if(string.IsNullOrWhiteSpace(input.Name)||input.Name.Trim().Length is <2 or >200||email.Length>254||!System.Net.Mail.MailAddress.TryCreate(email,out var address)||address.Address!=email||email.EndsWith(".invalid")||string.IsNullOrEmpty(input.Password)||input.Password.Length<12||Encoding.UTF8.GetByteCount(input.Password)>72)return Results.BadRequest(new{error="Informe nome, e-mail válido e senha de pelo menos 12 caracteres (máximo 72 bytes)"});
 if(!input.AcceptTerms)return Results.BadRequest(new{error="É necessário aceitar os termos de uso e ciência do tratamento de dados cadastrais"});
 if(await db.Users.IgnoreQueryFilters().AnyAsync(x=>x.Email==email))return Results.Conflict(new{error="E-mail já cadastrado"});
 if(input.Role!=null&&!new[]{"customer","entrepreneur"}.Contains(input.Role))return Results.BadRequest(new{error="Perfil de cadastro inválido"});
 var u=new AppUser{Name=input.Name.Trim(),Email=email,PasswordHash=Security.Hash(input.Password),Role=input.Role??"customer",TermsAcceptedAt=DateTime.UtcNow};
 db.Users.Add(u);await db.SaveChangesAsync();return Results.Ok(new{token=Security.Token(u,settings),user=new{u.Id,u.Name,u.Email,u.Role,u.Username,u.IsDemo}});
}).RequireRateLimiting("auth");
app.MapPost("/api/auth/login",async (LoginDto input,AppDb db,IConfiguration settings)=>{
 var email=(input.Email??"").Trim().ToLowerInvariant().Replace("usuário","usuario");
 if(string.IsNullOrEmpty(input.Password)||email.Length>254)return Results.Unauthorized();
 // Login selects the new account independently of any previous session token.
 var demoEnabled=DemoData.Enabled(settings);
 var u=await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(x=>(x.Email==email||x.Username==email)&&(demoEnabled||!x.IsDemo));
 if(u==null||!u.IsActive||!Security.Verify(input.Password,u.PasswordHash))return Results.Unauthorized();
 return Results.Ok(new{token=Security.Token(u,settings),user=new{u.Id,u.Name,u.Email,u.Role,u.Username,u.IsDemo}});
}).RequireRateLimiting("auth");
var auth=app.MapGroup("/api").RequireAuthorization();
// Perfis demonstrativos de solicitante não podem assumir a gestão de prestadoras.
auth.AddEndpointFilter(async(context,next)=>{
 var request=context.HttpContext.Request;var user=context.HttpContext.User;
 if(user.FindFirstValue("is_demo")=="true"&&request.Path=="/api/admin/companies/import")return Results.Forbid();
 if(user.FindFirstValue("is_demo")=="true"&&user.IsInRole("customer")&&
  (request.Path.StartsWithSegments("/api/seller")||request.Path=="/api/claims"))return Results.Forbid();
 return await next(context);
});
var privateRoot=cfg["Storage:PrivatePath"]??Path.GetFullPath(Path.Combine(uploadRoot,"..","private-payments"));
Directory.CreateDirectory(privateRoot);
V3Routes.Map(app,auth,uploadRoot,privateRoot);
auth.MapGet("/auth/me",async (ClaimsPrincipal user,AppDb db)=>{
 var u=await db.Users.FindAsync(user.UserId());return u==null?Results.NotFound():Results.Ok(new{u.Id,u.Name,u.Email,u.Role,u.Username,u.IsDemo});
});
auth.MapPut("/auth/profile",async (UpdateProfileDto input,ClaimsPrincipal user,AppDb db)=>{
 var u=await db.Users.FindAsync(user.UserId());if(u==null)return Results.NotFound();
 if(string.IsNullOrWhiteSpace(input.Name)||input.Name.Trim().Length is <2 or >200)return Results.BadRequest();u.Name=input.Name.Trim();
 if(!string.IsNullOrWhiteSpace(input.NewPassword)){
  if(u.IsDemo)return Results.BadRequest(new{error="As contas compartilhadas de demonstração mantêm suas senhas de acesso informadas na tela de login"});
  if(input.NewPassword.Length<12||Encoding.UTF8.GetByteCount(input.NewPassword)>72||!Security.Verify(input.CurrentPassword??"",u.PasswordHash))return Results.BadRequest(new{error="Senha atual inválida ou nova senha fora dos limites de 12 caracteres a 72 bytes"});
  u.PasswordHash=Security.Hash(input.NewPassword);
 }
 await db.SaveChangesAsync();return Results.Ok(new{u.Id,u.Name,u.Email,u.Role,u.Username,u.IsDemo});
});

// DIRETÓRIO PÚBLICO: sem contatos pessoais da base administrativa.
app.MapGet("/api/categories",async(AppDb db)=>await db.Companies.Where(x=>x.IsPublished).GroupBy(x=>x.Category).Select(g=>new{category=g.Key,count=g.Count()}).OrderByDescending(x=>x.count).ToListAsync()).RequireRateLimiting("public");
app.MapGet("/api/companies",async(string? q,string? category,int? page,int? limit,AppDb db)=>{
 var query=db.Companies.AsNoTracking().Where(c=>c.IsPublished);
 if(!string.IsNullOrWhiteSpace(q)){var term=q.Trim();query=query.Where(c=>c.Name.Contains(term)||c.Activity.Contains(term)||c.Cnae.Contains(term)||db.Staff.Any(s=>s.CompanyId==c.Id&&s.Active&&(s.Name.Contains(term)||s.Title.Contains(term)||s.Skills.Contains(term))));}
 if(!string.IsNullOrWhiteSpace(category))query=query.Where(c=>c.Category==category);
 int p=Math.Max(1,page??1),sz=Math.Clamp(limit??24,1,100);int total=await query.CountAsync();
 var companies=await query.OrderBy(x=>x.Name).Skip((p-1)*sz).Take(sz).ToListAsync();
 var ids=companies.Select(x=>x.Id).ToList();
 var rating=await db.Reviews.AsNoTracking().Where(x=>ids.Contains(x.CompanyId)).GroupBy(x=>x.CompanyId)
   .Select(g=>new{Id=g.Key,Average=g.Average(x=>(double)x.Stars),Count=g.Count()}).ToListAsync();
 var offers=await db.Listings.AsNoTracking().Where(x=>ids.Contains(x.CompanyId)&&x.Active).GroupBy(x=>x.CompanyId)
   .Select(g=>new{Id=g.Key,Count=g.Count(),Min=g.Min(x=>x.Price)}).ToListAsync();
 return Results.Ok(new{total,page=p,limit=sz,data=companies.Select(c=>{
   var r=rating.FirstOrDefault(x=>x.Id==c.Id);var o=offers.FirstOrDefault(x=>x.Id==c.Id);
   return Security.PublicCompany(c,r?.Average??0,r?.Count??0,o?.Count??0,o?.Min);
 }).ToList()});
}).RequireRateLimiting("public");
app.MapGet("/api/companies/{id:guid}",async(Guid id,AppDb db)=>{
 var c=await db.Companies.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id&&x.IsPublished);
 if(c==null)return Results.NotFound();
 var rev=await db.Reviews.Where(x=>x.CompanyId==id).GroupBy(x=>x.CompanyId).Select(g=>new{Count=g.Count(),Average=g.Average(x=>(double)x.Stars)}).FirstOrDefaultAsync();
 var listings=await db.Listings.Where(x=>x.CompanyId==id&&x.Active).ToListAsync();
 return Results.Ok(Security.PublicCompany(c,rev?.Average??0,rev?.Count??0,listings.Count,listings.Count==0?null:listings.Min(x=>x.Price)));
}).RequireRateLimiting("public");
app.MapGet("/api/companies/{id:guid}/listings",async(Guid id,AppDb db)=>await db.Listings.AsNoTracking().Where(x=>x.CompanyId==id&&x.Active&&db.Companies.Any(c=>c.Id==id&&c.IsPublished)).OrderBy(x=>x.Name).ToListAsync());
app.MapGet("/api/companies/{id:guid}/reviews",async(Guid id,AppDb db)=>await (from r in db.Reviews join u in db.Users on r.UserId equals u.Id where r.CompanyId==id&&db.Companies.Any(c=>c.Id==id&&c.IsPublished) orderby r.CreatedAt descending select new{r.Id,r.Stars,r.Body,r.CreatedAt,author=u.Name}).Take(100).ToListAsync());

// Agenda pública: revela somente horários efetivamente confirmados, sem dados de clientes.
app.MapGet("/api/companies/{id:guid}/busy",async(Guid id,string date,AppDb db)=>{
 if(!DateOnly.TryParseExact(date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var day))
  return Results.BadRequest(new{error="Data inválida"});
 if(!await db.Companies.AnyAsync(x=>x.Id==id&&x.IsPublished))return Results.NotFound();
 var brt=TimeSpan.FromHours(-3);
 var start=new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue),brt).UtcDateTime;
 var end=start.AddDays(1);
 var booked=await db.Appointments.AsNoTracking().Where(x=>x.CompanyId==id&&x.ScheduledAt>=start&&x.ScheduledAt<end&&
   (x.Status=="confirmed"||x.Status=="in_progress")).Select(x=>x.ScheduledAt).ToListAsync();
 return Results.Ok(new{date,busy=booked.Select(x=>new DateTimeOffset(DateTime.SpecifyKind(x,DateTimeKind.Utc)).ToOffset(brt).ToString("HH:mm")).ToList(),notice="Horários livres são apenas solicitações; dependem de confirmação da prestadora"});
}).RequireRateLimiting("public");

// Favoritos persistidos no MySQL e vinculados a uma conta.
auth.MapGet("/favorites",async(ClaimsPrincipal user,AppDb db)=>{
 var ids=await db.CustomerFavorites.AsNoTracking().Where(x=>x.UserId==user.UserId()).OrderByDescending(x=>x.CreatedAt).Select(x=>x.CompanyId).ToListAsync();
 var c=await db.Companies.AsNoTracking().Where(x=>ids.Contains(x.Id)&&x.IsPublished).ToListAsync();
 var ratings=await db.Reviews.AsNoTracking().Where(x=>ids.Contains(x.CompanyId)).GroupBy(x=>x.CompanyId)
   .Select(g=>new{Id=g.Key,Count=g.Count(),Average=g.Average(x=>(double)x.Stars)}).ToListAsync();
 var listings=await db.Listings.AsNoTracking().Where(x=>ids.Contains(x.CompanyId)&&x.Active).GroupBy(x=>x.CompanyId)
   .Select(g=>new{Id=g.Key,Count=g.Count(),Min=g.Min(x=>x.Price)}).ToListAsync();
 return Results.Ok(ids.Join(c,id=>id,x=>x.Id,(id,x)=>{
   var rating=ratings.FirstOrDefault(r=>r.Id==id);var offers=listings.FirstOrDefault(l=>l.Id==id);
   return Security.PublicCompany(x,rating?.Average??0,rating?.Count??0,offers?.Count??0,offers?.Min);
 }).ToList());
});
auth.MapPost("/favorites/{companyId:guid}",async(Guid companyId,ClaimsPrincipal user,AppDb db)=>{
 if(!await db.Companies.AnyAsync(x=>x.Id==companyId&&x.IsPublished))return Results.NotFound();
 var id=user.UserId();if(await db.CustomerFavorites.AnyAsync(x=>x.CompanyId==companyId&&x.UserId==id))return Results.Ok(new{favorite=true});
 db.CustomerFavorites.Add(new CustomerFavorite{CompanyId=companyId,UserId=id});
 try{await db.SaveChangesAsync();}catch(DbUpdateException){return Results.Ok(new{favorite=true});}
 return Results.Ok(new{favorite=true});
});
auth.MapDelete("/favorites/{companyId:guid}",async(Guid companyId,ClaimsPrincipal user,AppDb db)=>{
 var f=await db.CustomerFavorites.FirstOrDefaultAsync(x=>x.CompanyId==companyId&&x.UserId==user.UserId());
 if(f!=null){db.CustomerFavorites.Remove(f);await db.SaveChangesAsync();}
 return Results.NoContent();
});

// EMPREENDEDORAS: solicitação de vínculo com CNPJ, sempre aprovada por administrador.
auth.MapPost("/claims",async(ClaimDto form,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FirstOrDefaultAsync(x=>x.Cnpj==Security.Digits(form.Cnpj));
 if(c==null)return Results.NotFound(new{error="CNPJ não está no cadastro; solicite nova empresa"});
 if(c.OwnerId!=null)return Results.Conflict(new{error="Empresa já vinculada; procure a administração"});
 if(string.IsNullOrWhiteSpace(form.Evidence)||form.Evidence.Trim().Length is <12 or >4000)return Results.BadRequest(new{error="Descreva como comprovar a responsabilidade pelo negócio (12 a 4000 caracteres)"});
 if(await db.Claims.AnyAsync(x=>x.CompanyId==c.Id&&x.UserId==user.UserId()&&x.Status=="pending"))return Results.Conflict(new{error="Já existe solicitação pendente"});
 var claim=new CompanyClaim{CompanyId=c.Id,UserId=user.UserId(),Evidence=form.Evidence.Trim()};db.Claims.Add(claim);await db.SaveChangesAsync();return Results.Ok(new{claim.Id,claim.Status});
});
auth.MapGet("/claims/mine",async(ClaimsPrincipal user,AppDb db)=>await db.Claims.Where(x=>x.UserId==user.UserId()).OrderByDescending(x=>x.CreatedAt).ToListAsync());
auth.MapPost("/seller/companies",async(NewCompanyDto form,ClaimsPrincipal user,AppDb db)=>{
 var cnpj=Security.Digits(form.Cnpj);
 var cnae=(form.Cnae??"").Trim();
 if(!ValidCnpj(cnpj)||string.IsNullOrWhiteSpace(form.Name)||form.Name.Trim().Length is <2 or >200||cnae.Length!=7||!cnae.All(char.IsAsciiDigit)||(form.Category?.Length??0)>100)return Results.BadRequest(new{error="Informe CNPJ válido, nome e CNAE principal com sete dígitos"});
 if(await db.Companies.IgnoreQueryFilters().AnyAsync(x=>x.Cnpj==cnpj))return Results.Conflict(new{error="Empresa já cadastrada. Utilize Solicitar vínculo"});
 var c=new Company{Cnpj=cnpj,IsDemo=user.FindFirstValue("is_demo")=="true",OperatorName=user.FindFirstValue(ClaimTypes.Name)??"",Name=form.Name.Trim(),Cnae=cnae,Category=form.Category??"Outras atividades",Activity=form.Activity??"",City=form.City??"Barcarena",State="PA",Neighborhood=form.Neighborhood??"",Region=form.Region??"",OwnerId=user.UserId(),OwnerStatus="claimed",ReviewStatus="review",IsPublished=false};
 db.Companies.Add(c);await db.SaveChangesAsync();return Results.Ok(new{c.Id,c.ReviewStatus,message="Cadastro recebido. Publicação depende de aprovação da administração."});
});
auth.MapGet("/seller/companies",async(ClaimsPrincipal user,AppDb db)=>await db.Companies.Where(x=>x.OwnerId==user.UserId()).OrderBy(x=>x.Name).ToListAsync());
auth.MapPut("/seller/companies/{id:guid}",async(Guid id,UpdateCompanyDto f,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FindAsync(id);if(c==null)return Results.NotFound();if(!Security.Owns(user,c))return Results.Forbid();
 if(string.IsNullOrWhiteSpace(f.Name)||f.Name.Trim().Length is <2 or >200||(f.Description?.Length??0)>4000||(f.ContactEmail?.Length??0)>254)return Results.BadRequest();
 if(!V3Routes.SafeMediaUrl(f.ImageUrl))return Results.BadRequest(new{error="Endereço de imagem inválido"});
 c.Name=f.Name.Trim();c.Description=f.Description?.Trim()??"";c.ImageUrl=f.ImageUrl?.Trim()??"";
 c.ContactEmail=f.ContactEmail?.Trim()??"";c.ContactPhone=Security.Digits(f.ContactPhone);
 c.ContactPublic=f.ContactPublic;c.Neighborhood=f.Neighborhood??c.Neighborhood;
 await db.SaveChangesAsync();return Results.Ok(c);
});
// LISTAGENS, ESTOQUE E SERVIÇOS
auth.MapGet("/seller/listings",async(Guid companyId,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FindAsync(companyId);if(c==null)return Results.NotFound();if(!Security.Owns(user,c))return Results.Forbid();
 return Results.Ok(await db.Listings.Where(x=>x.CompanyId==companyId).OrderByDescending(x=>x.CreatedAt).ToListAsync());
});
auth.MapPost("/seller/listings",async(ListingDto f,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FindAsync(f.CompanyId);if(c==null)return Results.NotFound();if(!Security.Owns(user,c))return Results.Forbid();
 if(string.IsNullOrWhiteSpace(f.Name)||f.Name.Trim().Length is <2 or >200||(f.Description?.Length??0)>4000||f.Price<0||f.Price>1000000||!new[]{"service","product"}.Contains(f.Kind)||f.Stock<0||!V3Routes.SafeMediaUrl(f.ImageUrl))return Results.BadRequest(new{error="Confira nome, descrição, preço, estoque e URL de imagem da oferta"});
 var l=new Listing{CompanyId=c.Id,Name=f.Name.Trim(),Description=f.Description??"",Kind=f.Kind,Price=f.Price,Stock=f.Kind=="service"?null:f.Stock,ImageUrl=f.ImageUrl??"",Active=true};
 db.Listings.Add(l);await db.SaveChangesAsync();return Results.Ok(l);
});
auth.MapPut("/seller/listings/{id:guid}",async(Guid id,ListingUpdateDto f,ClaimsPrincipal user,AppDb db)=>{
 var l=await db.Listings.FindAsync(id);if(l==null)return Results.NotFound();var c=await db.Companies.FindAsync(l.CompanyId);if(c==null||!Security.Owns(user,c))return Results.Forbid();
 if(string.IsNullOrWhiteSpace(f.Name)||f.Name.Trim().Length is <2 or >200||(f.Description?.Length??0)>4000||f.Price<0||f.Price>1000000||f.Stock<0||!V3Routes.SafeMediaUrl(f.ImageUrl))return Results.BadRequest(new{error="Confira nome, descrição, preço, estoque e URL de imagem da oferta"});
 l.Name=f.Name.Trim();l.Description=f.Description??"";l.Price=f.Price;l.Stock=l.Kind=="service"?null:f.Stock;l.ImageUrl=f.ImageUrl??"";l.Active=f.Active;
 await db.SaveChangesAsync();return Results.Ok(l);
});
auth.MapDelete("/seller/listings/{id:guid}",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
 var l=await db.Listings.FindAsync(id);if(l==null)return Results.NotFound();var c=await db.Companies.FindAsync(l.CompanyId);if(c==null||!Security.Owns(user,c))return Results.Forbid();l.Active=false;await db.SaveChangesAsync();return Results.NoContent();
});
// EQUIPE
auth.MapGet("/seller/team",async(Guid companyId,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FindAsync(companyId);if(c==null)return Results.NotFound();if(!Security.Owns(user,c))return Results.Forbid();return Results.Ok(await db.Staff.Where(x=>x.CompanyId==companyId).ToListAsync());
});
auth.MapPost("/seller/team",async(StaffDto f,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FindAsync(f.CompanyId);if(c==null)return Results.NotFound();if(!Security.Owns(user,c))return Results.Forbid();
 if(!V3Routes.ValidStaff(f.Name,f.Gender,f.ImageUrl,f.Biography))return Results.BadRequest(new{error="Dados profissionais inválidos"});
 var s=new StaffMember{CompanyId=c.Id,Name=f.Name.Trim(),Title=(f.Title??"").Trim(),Relationship=(f.Relationship??"").Trim(),Skills=(f.Skills??"").Trim(),Gender=f.Gender??"nao_informado",ImageUrl=f.ImageUrl??"",Biography=f.Biography??"",Availability=f.Availability=="busy"?"busy":"available",Active=true};db.Staff.Add(s);await db.SaveChangesAsync();return Results.Ok(s);
});
auth.MapPut("/seller/team/{id:guid}/availability",async(Guid id,StaffAvailabilityDto f,ClaimsPrincipal user,AppDb db)=>{
 var s=await db.Staff.FindAsync(id);if(s==null)return Results.NotFound();
 var company=await db.Companies.FindAsync(s.CompanyId);if(company==null||!Security.Owns(user,company))return Results.Forbid();
 if(!new[]{"available","busy"}.Contains(f.Availability))return Results.BadRequest();
 s.Availability=f.Availability;await db.SaveChangesAsync();return Results.Ok(s);
});
auth.MapDelete("/seller/team/{id:guid}",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
 var s=await db.Staff.FindAsync(id);if(s==null)return Results.NotFound();var c=await db.Companies.FindAsync(s.CompanyId);if(c==null||!Security.Owns(user,c))return Results.Forbid();s.Active=false;await db.SaveChangesAsync();return Results.NoContent();
});
// Fluxo unificado: contratação e solicitação de agenda numa única transação.
// Não aprova o horário nem a quitação: ambas dependem dos atores responsáveis.
auth.MapPost("/checkout",async(CheckoutDto f,ClaimsPrincipal user,AppDb db,PixGateway gateway)=>{
 if(f.Quantity<1||f.Quantity>30||!new[]{"pix","offline","demo"}.Contains(f.PaymentMethod))return Results.BadRequest(new{error="Quantidade ou forma de pagamento inválida"});
 if(!DemoPayments.Valid(f.PaymentMethod,f.DemoPaymentMethod))return Results.BadRequest(new{error="Selecione uma forma de pagamento demonstrativo válida"});
 if(f.PaymentMethod=="pix"&&!gateway.Enabled)return Results.BadRequest(new{error="PIX não habilitado. Selecione pagamento combinado"});
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
 await V3Routes.LockListingAsync(db,f.ListingId);
 var listing=await db.Listings.FirstOrDefaultAsync(x=>x.Id==f.ListingId&&x.Active);
 if(listing==null)return Results.NotFound(new{error="Oferta não encontrada"});
 await V3Routes.LockCompanyAsync(db,listing.CompanyId);
 var c=await db.Companies.FindAsync(listing.CompanyId);
 if(c==null||!c.IsPublished||c.OwnerId==null)return Results.BadRequest(new{error="Empresa ainda não habilitada para contratar"});
 if(c.OwnerId==user.UserId())return Results.BadRequest(new{error="Não é possível contratar o próprio negócio"});
 if(c.IsDemo&&(f.PaymentMethod!="demo"||!DemoData.Enabled(cfg)))return Results.BadRequest(new{error="Negócios fictícios aceitam somente pagamento de demonstração"});
 if(!c.IsDemo&&(f.PaymentMethod=="demo"||user.FindFirstValue("is_demo")=="true"))return Results.BadRequest(new{error="Contas e pagamentos de demonstração só podem contratar negócios fictícios"});
 if(listing.Kind=="service"){
   if(f.Quantity!=1||f.ScheduledAt==null)return Results.BadRequest(new{error="Selecione dia e horário para contratar o serviço"});
   var scheduled=f.ScheduledAt.Value.ToUniversalTime();
   if(scheduled<DateTime.UtcNow.AddMinutes(30)||scheduled>DateTime.UtcNow.AddDays(120))return Results.BadRequest(new{error="Selecione um horário futuro nos próximos 120 dias"});
   if(await db.Appointments.AnyAsync(x=>x.CompanyId==c.Id&&x.ScheduledAt==scheduled&&(x.Status=="confirmed"||x.Status=="in_progress")))return Results.Conflict(new{error="Horário já confirmado para outro atendimento"});
 }else if(f.ScheduledAt!=null)return Results.BadRequest(new{error="Produtos não aceitam agendamento"});
 if(listing.Stock!=null&&listing.Stock<f.Quantity)return Results.BadRequest(new{error="Estoque insuficiente"});
 if(listing.Stock!=null)listing.Stock-=f.Quantity;
 var order=new CustomerOrder{BuyerId=user.UserId(),CompanyId=listing.CompanyId,IsDemo=c.IsDemo,Total=listing.Price*f.Quantity,PaymentMethod=f.PaymentMethod,DemoPaymentMethod=c.IsDemo?DemoPayments.Normalize(f.DemoPaymentMethod):"",
   Status="pending",Lines=new List<OrderLine>{new(){ListingId=listing.Id,Name=listing.Name,Quantity=f.Quantity,UnitPrice=listing.Price}}};
 db.Orders.Add(order);
 Appointment? appointment=null;
 if(listing.Kind=="service"){
   appointment=new Appointment{CompanyId=listing.CompanyId,BuyerId=user.UserId(),ListingId=listing.Id,ScheduledAt=f.ScheduledAt!.Value.ToUniversalTime(),Notes=(f.Notes??"").Trim(),Status="requested"};
   appointment.OrderId=order.Id;db.Appointments.Add(appointment);
 }
 await db.SaveChangesAsync();await tx.CommitAsync();
 return Results.Ok(new{orderId=order.Id,order.Status,order.Total,appointmentId=appointment?.Id,appointmentStatus=appointment?.Status});
});

// PEDIDOS: valores calculados no servidor e demonstrações explicitamente identificadas.
auth.MapPost("/orders",async(CreateOrderDto f,ClaimsPrincipal user,AppDb db,PixGateway gateway)=>{
 if(f.PaymentMethod=="pix"&&!gateway.Enabled)return Results.BadRequest(new{error="PIX ainda não configurado pela administração. Escolha pagamento combinado."});
 if(f.Quantity<1||f.Quantity>30||!new[]{"offline","pix","demo"}.Contains(f.PaymentMethod))return Results.BadRequest();
 if(!DemoPayments.Valid(f.PaymentMethod,f.DemoPaymentMethod))return Results.BadRequest(new{error="Selecione uma forma de pagamento demonstrativo válida"});
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
 await V3Routes.LockListingAsync(db,f.ListingId);
 var l=await db.Listings.FirstOrDefaultAsync(x=>x.Id==f.ListingId&&x.Active);
 if(l==null)return Results.NotFound(new{error="Oferta não encontrada"});
 await V3Routes.LockCompanyAsync(db,l.CompanyId);
 var company=await db.Companies.FindAsync(l.CompanyId);if(company==null||!company.IsPublished)return Results.BadRequest(new{error="Empresa não está publicada"});
 if(company.OwnerId==null||company.OwnerId==user.UserId())return Results.BadRequest(new{error="Negócio indisponível para esta contratação"});
 if(l.Kind=="service")return Results.BadRequest(new{error="Serviços devem ser contratados com dia e horário no fluxo de contratação"});
 if(company.IsDemo&&(f.PaymentMethod!="demo"||!DemoData.Enabled(cfg)))return Results.BadRequest(new{error="Negócios fictícios aceitam somente simulação"});
 if(!company.IsDemo&&(f.PaymentMethod=="demo"||user.FindFirstValue("is_demo")=="true"))return Results.BadRequest(new{error="Demonstração disponível somente para negócios fictícios"});
 if(l.Stock!=null&&l.Stock<f.Quantity)return Results.BadRequest(new{error="Estoque insuficiente"});
 if(l.Stock!=null)l.Stock-=f.Quantity;
 var total=l.Price*f.Quantity;var order=new CustomerOrder{BuyerId=user.UserId(),CompanyId=l.CompanyId,IsDemo=company.IsDemo,Total=total,PaymentMethod=f.PaymentMethod,DemoPaymentMethod=company.IsDemo?DemoPayments.Normalize(f.DemoPaymentMethod):"",Status="pending",Lines=new List<OrderLine>{new(){ListingId=l.Id,Name=l.Name,Quantity=f.Quantity,UnitPrice=l.Price}}};
 db.Orders.Add(order);await db.SaveChangesAsync();await tx.CommitAsync();
 return Results.Ok(new{order.Id,order.Status,order.Total,order.PaymentMethod});
});
auth.MapGet("/orders",async(Guid? companyId,ClaimsPrincipal user,AppDb db)=>{
 var q=db.Orders.Include(x=>x.Lines).AsNoTracking().AsQueryable();
 if(companyId.HasValue){var c=await db.Companies.FindAsync(companyId.Value);if(c==null||!Security.Owns(user,c))return Results.Forbid();q=q.Where(x=>x.CompanyId==companyId);}
 else if(!user.IsAdmin())q=q.Where(x=>x.BuyerId==user.UserId());
 return Results.Ok(await q.OrderByDescending(x=>x.CreatedAt).Take(300).ToListAsync());
});
auth.MapGet("/orders/{id:guid}",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
 var o=await db.Orders.Include(x=>x.Lines).FirstOrDefaultAsync(x=>x.Id==id);if(o==null)return Results.NotFound();
 var c=await db.Companies.FindAsync(o.CompanyId);if(o.BuyerId!=user.UserId()&&(c==null||!Security.Owns(user,c)))return Results.Forbid();return Results.Ok(o);
});
auth.MapPut("/seller/orders/{id:guid}/status",async(Guid id,OrderStatusDto f,ClaimsPrincipal user,AppDb db)=>{
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
 await V3Routes.LockOrderAsync(db,id);
 var o=await db.Orders.FindAsync(id);if(o==null)return Results.NotFound();var c=await db.Companies.FindAsync(o.CompanyId);if(c==null||!Security.Owns(user,c))return Results.Forbid();
 if(!new[]{"confirmed","fulfilled","cancelled"}.Contains(f.Status))return Results.BadRequest();
 if(f.Status=="fulfilled"&&(o.PaidAt==null||(o.Status!="confirmed"&&o.Status!="paid")))return Results.BadRequest(new{error="Confirme o pagamento após conferir o comprovante antes de concluir o pedido"});
 if(f.Status=="confirmed"&&o.Status!="pending"&&o.Status!="paid")return Results.BadRequest();
 if(f.Status=="confirmed"&&o.PaymentMethod=="pix"&&o.PaidAt==null)return Results.BadRequest(new{error="Pagamento PIX ainda não confirmado pelo provedor"});
 if(f.Status=="cancelled"&&(o.Status=="paid"||o.PaidAt!=null||o.Status=="fulfilled"))return Results.BadRequest(new{error="Pedido pago ou concluído exige procedimento formal de estorno ou devolução"});
 if(f.Status=="cancelled"&&o.PaymentMethod=="pix"&&!string.IsNullOrWhiteSpace(o.ExternalPaymentId))return Results.BadRequest(new{error="Cobrança PIX já emitida: o cancelamento requer conciliação com o provedor"});
 if(f.Status=="cancelled"&&await db.Appointments.AnyAsync(x=>x.OrderId==id&&(x.Status=="in_progress"||x.Status=="completed")))return Results.BadRequest(new{error="Atendimento iniciado ou finalizado exige análise antes do cancelamento do pedido"});
 if(f.Status=="cancelled"&&o.Status!="cancelled"){
  foreach(var line in await db.OrderLines.Where(x=>x.CustomerOrderId==id).ToListAsync()){var listing=await db.Listings.FindAsync(line.ListingId);if(listing?.Stock!=null)listing.Stock+=line.Quantity;}
 }
 if(f.Status=="cancelled"){foreach(var appointment in await db.Appointments.Where(x=>x.OrderId==id&&(x.Status=="requested"||x.Status=="confirmed")).ToListAsync())appointment.Status="cancelled";}
 o.Status=f.Status;await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(new{o.Id,o.Status});
});
// PAGAMENTO COMBINADO: responsável registra efetivo recebimento, com usuário e data.
auth.MapPut("/seller/orders/{id:guid}/offline-payment",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
 await V3Routes.LockOrderAsync(db,id);
 var order=await db.Orders.FindAsync(id);if(order==null)return Results.NotFound();
 var company=await db.Companies.FindAsync(order.CompanyId);if(company==null||!Security.Owns(user,company))return Results.Forbid();
 if(order.PaymentMethod!="offline"&&order.PaymentMethod!="demo")return Results.BadRequest(new{error="Somente pagamentos combinados ou de demonstração podem ser confirmados pela responsável"});
 if(order.PaymentMethod=="demo"&&(!DemoData.Enabled(cfg)||!order.IsDemo||!company.IsDemo))return Results.BadRequest(new{error="Simulação indisponível para este pedido"});
 if(order.PaymentReceiptId==null)return Results.BadRequest(new{error="O cliente precisa enviar o comprovante antes da confirmação"});
 if(order.Status=="cancelled"||order.Status=="payment_failed")return Results.BadRequest(new{error="Pedido cancelado ou recusado não pode ser marcado como pago"});
 if(order.PaidAt!=null)return Results.Ok(new{order.Id,order.Status,order.PaidAt});
 order.PaidAt=DateTime.UtcNow;order.PaymentConfirmedBy=user.UserId();order.PaymentEvidenceStatus="confirmed";
 if(order.Status!="fulfilled")order.Status="paid";
 await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(new{order.Id,order.Status,order.PaidAt});
});
// PIX MERCADO PAGO. O cliente nunca confirma pagamento apenas clicando em um botão.
auth.MapPost("/orders/{id:guid}/pix",async(Guid id,ClaimsPrincipal user,AppDb db,PixGateway gateway,CancellationToken ct)=>{
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
 await V3Routes.LockOrderAsync(db,id);
 var o=await db.Orders.FindAsync(new object[]{id},ct);if(o==null)return Results.NotFound();if(o.BuyerId!=user.UserId())return Results.Forbid();
 if(o.IsDemo||o.PaymentMethod!="pix"||o.Status!="pending")return Results.BadRequest(new{error="Pedido não aceita cobrança Pix"});
 if(!string.IsNullOrWhiteSpace(o.ExternalPaymentId))return Results.Ok(new{o.Id,o.ExternalPaymentId,o.PixCode,o.PixQrBase64});
 var buyer=await db.Users.FindAsync(new object[]{user.UserId()},ct);if(buyer==null)return Results.NotFound();
 var reply=await gateway.CreatePixAsync(o,buyer.Email,ct);if(!reply.ok)return Results.BadRequest(new{error=reply.error});
 o.PixCode=reply.code??"";o.PixQrBase64=reply.qr??"";o.ExternalPaymentId=reply.paymentId??"";await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
 return Results.Ok(new{o.Id,o.ExternalPaymentId,o.PixCode,o.PixQrBase64});
});
auth.MapGet("/orders/{id:guid}/payment",async(Guid id,ClaimsPrincipal user,AppDb db,PixGateway gateway,CancellationToken ct)=>{
 var o=await db.Orders.FindAsync(new object[]{id},ct);if(o==null)return Results.NotFound();if(o.BuyerId!=user.UserId())return Results.Forbid();
 if(o.PaymentMethod=="pix"&&!string.IsNullOrWhiteSpace(o.ExternalPaymentId)&&o.Status=="pending")await gateway.ReconcileAsync(db,o.ExternalPaymentId,ct);
 return Results.Ok(new{o.Id,o.Status,o.Total,o.PaymentMethod,o.PixCode,o.PixQrBase64});
});
app.MapPost("/api/payments/mercadopago/webhook",async(HttpRequest request,AppDb db,PixGateway gateway,CancellationToken ct)=>{
 // Notification is untrusted; fetch payment from Mercado Pago over authenticated server-to-server API.
 string? id=request.Query["data.id"].FirstOrDefault();
 if(string.IsNullOrWhiteSpace(id)){
  try{using var json=await JsonDocument.ParseAsync(request.Body,cancellationToken:ct);if(json.RootElement.TryGetProperty("data",out var d)&&d.TryGetProperty("id",out var p))id=p.ToString();}catch(JsonException){}
 }
 if(string.IsNullOrWhiteSpace(id))return Results.Ok(new{received=true});
 await gateway.ReconcileAsync(db,id,ct);
 return Results.Ok(new{received=true});
}).RequireRateLimiting("public");
// AGENDAMENTOS
// New appointments must share the transactional checkout with their order.
// Retain a descriptive response for old clients instead of accepting an orphan booking.
auth.MapPost("/appointments",()=>Results.BadRequest(new{error="Para solicitar um serviço, use a contratação com dia, horário e forma de pagamento"}));
auth.MapGet("/appointments",async(Guid? companyId,ClaimsPrincipal user,AppDb db)=>{
 var q=db.Appointments.AsNoTracking().AsQueryable();
 if(companyId.HasValue){var c=await db.Companies.FindAsync(companyId.Value);if(c==null||!Security.Owns(user,c))return Results.Forbid();q=q.Where(x=>x.CompanyId==companyId);}
 else if(!user.IsAdmin())q=q.Where(x=>x.BuyerId==user.UserId());
 var items=await q.OrderByDescending(x=>x.ScheduledAt).Take(300).ToListAsync();
 var companyIds=items.Select(x=>x.CompanyId).Distinct().ToList();
 var listingIds=items.Where(x=>x.ListingId!=null).Select(x=>x.ListingId!.Value).Distinct().ToList();
 var customerIds=items.Select(x=>x.BuyerId).Distinct().ToList();
 var companies=await db.Companies.Where(x=>companyIds.Contains(x.Id)).Select(x=>new{x.Id,x.Name,x.ImageUrl}).ToListAsync();
 var offers=await db.Listings.Where(x=>listingIds.Contains(x.Id)).Select(x=>new{x.Id,x.Name,x.Price}).ToListAsync();
 var buyers=await db.Users.Where(x=>customerIds.Contains(x.Id)).Select(x=>new{x.Id,x.Name}).ToListAsync();
 return Results.Ok(items.Select(a=>new{
   a.Id,a.CompanyId,a.BuyerId,a.ListingId,a.OrderId,a.ScheduledAt,a.Status,a.Notes,a.CreatedAt,
   companyName=companies.FirstOrDefault(c=>c.Id==a.CompanyId)?.Name??"Empresa",
   companyImageUrl=companies.FirstOrDefault(c=>c.Id==a.CompanyId)?.ImageUrl??"",
   serviceName=offers.FirstOrDefault(l=>l.Id==a.ListingId)?.Name??"Serviço",
   price=offers.FirstOrDefault(l=>l.Id==a.ListingId)?.Price??0,
   clientName=companyId.HasValue?buyers.FirstOrDefault(u=>u.Id==a.BuyerId)?.Name:null
 }).ToList());
});
auth.MapPut("/appointments/{id:guid}/cancel",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
 await V3Routes.LockAppointmentAsync(db,id);
 var a=await db.Appointments.FindAsync(id);
 if(a==null||a.BuyerId!=user.UserId())return Results.NotFound();
 if(a.Status!="requested")return Results.BadRequest(new{error="Somente solicitações ainda não confirmadas podem ser canceladas diretamente"});
 if(a.OrderId!=null){
   var order=await db.Orders.FindAsync(a.OrderId.Value);
   if(order!=null&&order.PaidAt!=null)return Results.BadRequest(new{error="Pagamento já registrado. Solicite cancelamento e eventual reembolso pela administração"});
   if(order!=null&&order.PaymentMethod=="pix"&&!string.IsNullOrWhiteSpace(order.ExternalPaymentId))return Results.BadRequest(new{error="Cobrança PIX emitida: solicite cancelamento ao atendimento após conciliação"});
   if(order!=null&&(order.Status=="pending"||order.Status=="confirmed"))order.Status="cancelled";
 }
 a.Status="cancelled";await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(new{a.Id,a.Status});
});
auth.MapPut("/seller/appointments/{id:guid}/status",async(Guid id,AppointmentStatusDto f,ClaimsPrincipal user,AppDb db)=>{
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
 await V3Routes.LockAppointmentAsync(db,id);
 var a=await db.Appointments.FindAsync(id);if(a==null)return Results.NotFound();var c=await db.Companies.FindAsync(a.CompanyId);if(c==null||!Security.Owns(user,c))return Results.Forbid();
 if(!new[]{"confirmed","in_progress","completed","cancelled","rejected"}.Contains(f.Status))return Results.BadRequest();
 var allowed=a.Status switch {
  "requested"=>new[]{"confirmed","rejected","cancelled"},
  "confirmed"=>new[]{"in_progress","cancelled"},
  "in_progress"=>new[]{"completed"},
  _=>Array.Empty<string>()
 };
 if(!allowed.Contains(f.Status))return Results.BadRequest(new{error="Mudança de situação não permitida. Recarregue a agenda"});
 var relatedOrder=a.OrderId!=null?await db.Orders.FindAsync(a.OrderId.Value):null;
 if(f.Status=="cancelled"||f.Status=="rejected"){
   if(relatedOrder!=null&&relatedOrder.PaidAt!=null)return Results.BadRequest(new{error="Atendimento já pago. Utilize o procedimento formal de cancelamento e reembolso"});
   if(relatedOrder!=null&&relatedOrder.PaymentMethod=="pix"&&!string.IsNullOrWhiteSpace(relatedOrder.ExternalPaymentId))return Results.BadRequest(new{error="Cobrança PIX já emitida: cancelar após conciliação com o provedor"});
   if(relatedOrder!=null&&(relatedOrder.Status=="pending"||relatedOrder.Status=="confirmed"))relatedOrder.Status="cancelled";
 }else{
   if(relatedOrder!=null&&(relatedOrder.Status=="cancelled"||relatedOrder.Status=="payment_failed"))return Results.BadRequest(new{error="Pedido cancelado ou recusado não aceita avanço do atendimento"});
   if(f.Status=="completed"&&relatedOrder!=null&&relatedOrder.PaidAt==null)return Results.BadRequest(new{error="Confira o comprovante e registre o recebimento antes de concluir o atendimento"});
 }
 if(f.Status=="confirmed"){
  if(a.ScheduledAt<DateTime.UtcNow)return Results.BadRequest(new{error="O horário solicitado já passou. Combine um novo horário com a cliente"});
  var other=await db.Appointments.AnyAsync(x=>x.CompanyId==a.CompanyId&&x.Id!=a.Id&&x.ScheduledAt==a.ScheduledAt&&
    (x.Status=="confirmed"||x.Status=="in_progress"));
  if(other)return Results.Conflict(new{error="Já existe um atendimento confirmado nesse mesmo horário"});
 }
 a.Status=f.Status;await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(a);
});
// CONVERSAS PRIVADAS
AuthConversationRoutes();
void AuthConversationRoutes(){
 auth.MapPost("/conversations",async(StartConversationDto f,ClaimsPrincipal user,AppDb db)=>{
  var c=await db.Companies.FindAsync(f.CompanyId);if(c==null||!c.IsPublished)return Results.NotFound();if(c.OwnerId==user.UserId())return Results.BadRequest(new{error="Não é possível conversar com seu próprio estabelecimento"});
  if(c.OwnerId==null)return Results.BadRequest(new{error="Empresa ainda não assumida pela responsável"});
  var conv=await db.Conversations.FirstOrDefaultAsync(x=>x.CompanyId==c.Id&&x.CustomerId==user.UserId());
  if(conv==null){conv=new Conversation{CompanyId=c.Id,CustomerId=user.UserId()};db.Conversations.Add(conv);await db.SaveChangesAsync();}
  return Results.Ok(conv);
 });
 auth.MapGet("/conversations",async(ClaimsPrincipal user,AppDb db)=>{
  var userId=user.UserId();var owned=await db.Companies.Where(x=>x.OwnerId==userId).Select(x=>x.Id).ToListAsync();
  var list=await db.Conversations.AsNoTracking().Where(x=>x.CustomerId==userId||owned.Contains(x.CompanyId))
     .OrderByDescending(x=>x.UpdatedAt).Take(100).ToListAsync();
  var companyIds=list.Select(c=>c.CompanyId).ToList();var customerIds=list.Select(c=>c.CustomerId).ToList();
  var companies=await db.Companies.Where(x=>companyIds.Contains(x.Id)).Select(x=>new{x.Id,x.Name,x.ImageUrl}).ToListAsync();
  var customers=await db.Users.Where(x=>customerIds.Contains(x.Id)).Select(x=>new{x.Id,x.Name}).ToListAsync();
  var convIds=list.Select(c=>c.Id).ToList();
  var lastMessages=await db.Messages.Where(x=>convIds.Contains(x.ConversationId)).OrderByDescending(x=>x.CreatedAt).ToListAsync();
  return Results.Ok(list.Select(c=>new{c.Id,c.CompanyId,c.CustomerId,c.UpdatedAt,
    companyName=companies.FirstOrDefault(x=>x.Id==c.CompanyId)?.Name??"Empresa",
    companyImageUrl=companies.FirstOrDefault(x=>x.Id==c.CompanyId)?.ImageUrl??"",
    customerName=customers.FirstOrDefault(x=>x.Id==c.CustomerId)?.Name??"Cliente",
    lastMessage=lastMessages.FirstOrDefault(x=>x.ConversationId==c.Id)?.Body??""}).ToList());
 });
 auth.MapGet("/conversations/{id:guid}/messages",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
  var c=await db.Conversations.FindAsync(id);if(c==null)return Results.NotFound();var company=await db.Companies.FindAsync(c.CompanyId);
  if(c.CustomerId!=user.UserId()&&(company==null||!Security.Owns(user,company)))return Results.Forbid();
  return Results.Ok(await db.Messages.Where(x=>x.ConversationId==id).OrderBy(x=>x.CreatedAt).Take(500).ToListAsync());
 });
 auth.MapPost("/conversations/{id:guid}/messages",async(Guid id,MessageDto f,ClaimsPrincipal user,AppDb db)=>{
  var c=await db.Conversations.FindAsync(id);if(c==null)return Results.NotFound();var company=await db.Companies.FindAsync(c.CompanyId);
  if(c.CustomerId!=user.UserId()&&(company==null||!Security.Owns(user,company)))return Results.Forbid();
  if(string.IsNullOrWhiteSpace(f.Body)||f.Body.Length>3000)return Results.BadRequest();
  var m=new ChatMessage{ConversationId=id,SenderId=user.UserId(),Body=f.Body.Trim()};db.Messages.Add(m);c.UpdatedAt=DateTime.UtcNow;await db.SaveChangesAsync();return Results.Ok(m);
 });
}
// COMUNIDADE E AVALIAÇÕES
app.MapGet("/api/community/posts",async(AppDb db)=>await (from p in db.Posts join u in db.Users on p.UserId equals u.Id orderby p.CreatedAt descending select new{p.Id,p.Title,p.Body,p.CreatedAt,author=u.Name,likes=db.Likes.Count(l=>l.PostId==p.Id),comments=db.Comments.Count(c=>c.PostId==p.Id)}).Take(100).ToListAsync());
app.MapGet("/api/community/posts/{id:guid}/comments",async(Guid id,AppDb db)=>await(from c in db.Comments join u in db.Users on c.UserId equals u.Id where c.PostId==id orderby c.CreatedAt select new{c.Id,c.Body,c.CreatedAt,author=u.Name}).Take(200).ToListAsync());
auth.MapPost("/community/posts",async(PostDto f,ClaimsPrincipal user,AppDb db)=>{
 if(f.Title.Trim().Length<5||f.Title.Length>140||f.Body.Trim().Length<10||f.Body.Length>5000)return Results.BadRequest();
 var p=new CommunityPost{UserId=user.UserId(),Title=f.Title.Trim(),Body=f.Body.Trim()};db.Posts.Add(p);await db.SaveChangesAsync();return Results.Ok(p);
});
auth.MapPost("/community/posts/{id:guid}/like",async(Guid id,ClaimsPrincipal user,AppDb db)=>{
 if(!await db.Posts.AnyAsync(x=>x.Id==id))return Results.NotFound();var existing=await db.Likes.FirstOrDefaultAsync(x=>x.PostId==id&&x.UserId==user.UserId());
 if(existing!=null)db.Likes.Remove(existing);else db.Likes.Add(new PostLike{PostId=id,UserId=user.UserId()});await db.SaveChangesAsync();return Results.Ok(new{liked=existing==null});
});
auth.MapPost("/community/posts/{id:guid}/comments",async(Guid id,MessageDto f,ClaimsPrincipal user,AppDb db)=>{
 if(!await db.Posts.AnyAsync(x=>x.Id==id))return Results.NotFound();if(f.Body.Trim().Length<2||f.Body.Length>2000)return Results.BadRequest();
 var c=new PostComment{PostId=id,UserId=user.UserId(),Body=f.Body.Trim()};db.Comments.Add(c);await db.SaveChangesAsync();return Results.Ok(c);
});
auth.MapPost("/companies/{id:guid}/reviews",async(Guid id,ReviewDto f,ClaimsPrincipal user,AppDb db)=>{
 if(f.Stars<1||f.Stars>5||f.Body.Trim().Length<10||f.Body.Length>2000)return Results.BadRequest();
 if(!await db.Companies.AnyAsync(x=>x.Id==id&&x.IsPublished))return Results.NotFound();
 var eligible=await db.Orders.AnyAsync(x=>x.CompanyId==id&&x.BuyerId==user.UserId()&&(x.Status=="fulfilled"||x.Status=="paid"))||await db.Appointments.AnyAsync(x=>x.CompanyId==id&&x.BuyerId==user.UserId()&&x.Status=="completed");
 if(!eligible)return Results.BadRequest(new{error="Avaliações são permitidas após contratação ou atendimento concluído"});
 if(await db.Reviews.AnyAsync(x=>x.CompanyId==id&&x.UserId==user.UserId()))return Results.Conflict(new{error="Você já avaliou esta empresa"});
 var r=new CompanyReview{CompanyId=id,UserId=user.UserId(),Stars=f.Stars,Body=f.Body.Trim()};db.Reviews.Add(r);await db.SaveChangesAsync();return Results.Ok(r);
});
// FINANÇAS E INDICADORES: dados derivados de pedidos; demonstrações ficam no próprio escopo.
auth.MapGet("/seller/analytics",async(Guid companyId,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FindAsync(companyId);if(c==null)return Results.NotFound();if(!Security.Owns(user,c))return Results.Forbid();
 var orders=db.Orders.Where(x=>x.CompanyId==companyId);
 var paid=orders.Where(x=>x.PaidAt!=null && (x.Status=="paid" || x.Status=="confirmed" || x.Status=="fulfilled"));
 return Results.Ok(new{
  company=c.Name,products=await db.Listings.CountAsync(x=>x.CompanyId==companyId&&x.Active),
  orders=await orders.CountAsync(),pending=await orders.CountAsync(x=>x.Status=="pending"),
  revenue=await paid.SumAsync(x=>(decimal?)x.Total)??0m,
  appointments=await db.Appointments.CountAsync(x=>x.CompanyId==companyId),
  reviews=await db.Reviews.CountAsync(x=>x.CompanyId==companyId),
  monthly=await paid.GroupBy(x=>new{x.CreatedAt.Year,x.CreatedAt.Month}).Select(x=>new{year=x.Key.Year,month=x.Key.Month,total=x.Sum(o=>o.Total),orders=x.Count()}).OrderBy(x=>x.year).ThenBy(x=>x.month).ToListAsync()
 });
});
// PUBLICAÇÃO DE FOTO: URLs locais geradas pelo servidor, não upload arbitrário executável.
// ADMINISTRAÇÃO E CURADORIA
var admin=auth.MapGroup("/admin").RequireAuthorization(p=>p.RequireRole("admin"));
// Enable only during a controlled initial import; no private file enters the public repository.
if(cfg.GetValue<bool>("Import:Enabled")){
 admin.MapPost("/companies/import",async(List<Bootstrap.SeedCompany> records,ClaimsPrincipal user,AppDb db,CancellationToken ct)=>{
  if(user.FindFirstValue("is_demo")=="true")return Results.Forbid();
  try{return Results.Ok(await CompanyImport.ImportAsync(db,records,ct));}
  catch(CompanyImport.ValidationException ex){return Results.BadRequest(new{error=ex.Message});}
 });
}
admin.MapGet("/summary",async(AppDb db)=>Results.Ok(new{
 companies=await db.Companies.CountAsync(),published=await db.Companies.CountAsync(x=>x.IsPublished),
 needsReview=await db.Companies.CountAsync(x=>x.ReviewStatus=="review"),unclaimed=await db.Companies.CountAsync(x=>x.OwnerId==null),
 claimsPending=await db.Claims.CountAsync(x=>x.Status=="pending"),
 users=await db.Users.CountAsync(),listings=await db.Listings.CountAsync(),orders=await db.Orders.CountAsync()
}));
admin.MapGet("/companies",async(string? review,string? q,int? page,AppDb db)=>{
 var query=db.Companies.AsNoTracking().AsQueryable();if(!string.IsNullOrWhiteSpace(review))query=query.Where(x=>x.ReviewStatus==review);
 if(!string.IsNullOrWhiteSpace(q))query=query.Where(x=>x.Name.Contains(q)||x.Cnpj.Contains(q));
 int p=Math.Max(1,page??1);return Results.Ok(new{total=await query.CountAsync(),data=await query.OrderBy(x=>x.Name).Skip((p-1)*100).Take(100).ToListAsync()});
});
admin.MapPut("/companies/{id:guid}/review",async(Guid id,ModerationDto f,ClaimsPrincipal user,AppDb db)=>{
 var c=await db.Companies.FindAsync(id);if(c==null)return Results.NotFound();
 if(!new[]{"approved","rejected","review"}.Contains(f.Status))return Results.BadRequest();
 c.ReviewStatus=f.Status;c.IsPublished=f.Status=="approved";c.ReviewedAt=DateTime.UtcNow;c.ReviewedBy=user.UserId();await db.SaveChangesAsync();return Results.Ok(c);
});
admin.MapGet("/claims",async(AppDb db)=>await (from cl in db.Claims join u in db.Users on cl.UserId equals u.Id join c in db.Companies on cl.CompanyId equals c.Id where cl.Status=="pending" orderby cl.CreatedAt select new{cl.Id,cl.CompanyId,cl.UserId,cl.Evidence,cl.CreatedAt,company=c.Name,cnpj=c.Cnpj,applicant=u.Name,email=u.Email}).ToListAsync());
admin.MapPut("/claims/{id:guid}",async(Guid id,ModerationDto f,ClaimsPrincipal user,AppDb db)=>{
 if(!new[]{"approved","rejected"}.Contains(f.Status))return Results.BadRequest();
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
 var companyId=await db.Claims.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.CompanyId).FirstOrDefaultAsync();
 if(companyId==Guid.Empty)return Results.NotFound();
 await V3Routes.LockCompanyAsync(db,companyId);
 var cl=await db.Claims.FindAsync(id);if(cl==null||cl.Status!="pending")return Results.NotFound();
 var c=await db.Companies.FindAsync(cl.CompanyId);var u=await db.Users.FindAsync(cl.UserId);if(c==null||u==null)return Results.NotFound();
 if(f.Status=="approved"){
  if(c.OwnerId!=null)return Results.Conflict(new{error="Empresa já vinculada a outro usuário"});
  c.OwnerId=u.Id;c.OwnerStatus="claimed";c.ReviewStatus="approved";c.IsPublished=true;
  if(u.Role=="customer")u.Role="entrepreneur";
  foreach(var other in await db.Claims.Where(x=>x.CompanyId==c.Id&&x.Id!=cl.Id&&x.Status=="pending").ToListAsync())other.Status="rejected";
 }
 cl.Status=f.Status;cl.ReviewedAt=DateTime.UtcNow;cl.ReviewedBy=user.UserId();await db.SaveChangesAsync();await tx.CommitAsync();return Results.Ok(new{cl.Id,cl.Status});
});
admin.MapGet("/export/companies.csv",async(AppDb db)=>{
 var cs=await db.Companies.AsNoTracking().OrderBy(x=>x.Name).ToListAsync();var lines=new List<string>{"CNPJ;Nome;CNAE;Atividade;Categoria;Bairro;Regiao;Status_Revisao;Vinculo"};
 string Esc(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
 lines.AddRange(cs.Select(c=>string.Join(";",new[]{c.Cnpj,c.Name,c.Cnae,c.Activity,c.Category,c.Neighborhood,c.Region,c.ReviewStatus,c.OwnerStatus}.Select(Esc))));
 return Results.File(Encoding.UTF8.GetBytes("\uFEFF"+string.Join("\r\n",lines)),"text/csv","inovelas-empresas.csv");
});

app.MapFallback("/api/{**path}",()=>Results.NotFound(new{error="Recurso não encontrado"}));
app.MapFallbackToFile("index.html");
await Bootstrap.InitializeAsync(app);
app.Run();

static bool ValidCnpj(string c){
 if(c.Length!=14||c.All(x=>x==c[0]))return false;
 int Check(int len,int[] factors){int sum=0;for(int i=0;i<len;i++)sum+=(c[i]-'0')*factors[i];int v=sum%11;return v<2?0:11-v;}
 return Check(12,new[]{5,4,3,2,9,8,7,6,5,4,3,2})==c[12]-'0'&&Check(13,new[]{6,5,4,3,2,9,8,7,6,5,4,3,2})==c[13]-'0';
}
record RegisterDto(string Name,string Email,string Password,bool AcceptTerms,string? Role=null);
record LoginDto(string Email,string Password);
record UpdateProfileDto(string Name,string? CurrentPassword,string? NewPassword);
record ClaimDto(string Cnpj,string Evidence);
record NewCompanyDto(string Cnpj,string Name,string Cnae,string? Activity,string? Category,string? Neighborhood,string? Region,string? City);
record UpdateCompanyDto(string Name,string? Description,string? ImageUrl,string? ContactEmail,string? ContactPhone,bool ContactPublic,string? Neighborhood);
record ListingDto(Guid CompanyId,string Name,string? Description,string Kind,decimal Price,int? Stock,string? ImageUrl);
record ListingUpdateDto(string Name,string? Description,decimal Price,int? Stock,string? ImageUrl,bool Active);
record StaffDto(Guid CompanyId,string Name,string? Title,string? Relationship,string? Skills,string? Gender=null,string? ImageUrl=null,string? Biography=null,string? Availability=null);
record StaffAvailabilityDto(string Availability);
record CreateOrderDto(Guid ListingId,int Quantity,string PaymentMethod,string? DemoPaymentMethod=null);
record CheckoutDto(Guid ListingId,int Quantity,string PaymentMethod,DateTime? ScheduledAt,string? Notes,string? DemoPaymentMethod=null);
record OrderStatusDto(string Status);
record CreateAppointmentDto(Guid CompanyId,Guid ListingId,DateTime ScheduledAt,string? Notes);
record AppointmentStatusDto(string Status);
record StartConversationDto(Guid CompanyId);
record MessageDto(string Body);
record PostDto(string Title,string Body);
record ReviewDto(int Stars,string Body);
record ModerationDto(string Status);
