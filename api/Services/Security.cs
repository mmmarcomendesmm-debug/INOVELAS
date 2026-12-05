using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
namespace InovElas;
public static class Security {
 public static Guid UserId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
 public static bool IsAdmin(this ClaimsPrincipal user)=>user.IsInRole("admin");
 public static string Hash(string pwd)=>BCrypt.Net.BCrypt.HashPassword(pwd,12);
 public static bool Verify(string pwd,string hashed)=>BCrypt.Net.BCrypt.Verify(pwd,hashed);
 public static string Token(AppUser user,IConfiguration cfg) {
  var key=cfg["Jwt:Key"]??throw new InvalidOperationException("Jwt__Key não configurada");
  if(Encoding.UTF8.GetByteCount(key)<32)throw new InvalidOperationException("Jwt__Key deve ter no mínimo 32 bytes");
  var claims=new[]{new Claim(ClaimTypes.NameIdentifier,user.Id.ToString()),new Claim(ClaimTypes.Email,user.Email),new Claim(ClaimTypes.Role,user.Role),new Claim(ClaimTypes.Name,user.Name),new Claim("is_demo",user.IsDemo?"true":"false")};
  var creds=new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),SecurityAlgorithms.HmacSha256);
  return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer:"inovelas",audience:"inovelas-web",claims:claims,expires:DateTime.UtcNow.AddHours(12),signingCredentials:creds));
 }
 public static bool Owns(ClaimsPrincipal u,Company company)=>(u.FindFirstValue("is_demo")!="true"||company.IsDemo)&&(u.IsAdmin()||(company.OwnerId!=null && company.OwnerId==u.UserId()));
 public static string Digits(string? input)=>new string((input??"").Where(char.IsAsciiDigit).ToArray());
 public static object PublicCompany(Company c,double ratingAverage=0,int reviewCount=0,int listingCount=0,decimal? fromPrice=null)=>new{
  c.Id,c.Name,c.OperatorName,c.IsDemo,c.Cnae,c.Activity,c.Category,c.Region,c.Neighborhood,c.City,c.State,c.Description,c.ImageUrl,c.OwnerStatus,
  ratingAverage,reviewCount,listingCount,fromPrice,
  ContactEmail=c.ContactPublic?c.ContactEmail:null,ContactPhone=c.ContactPublic?c.ContactPhone:null
 };
}
