using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace InovElas;
public class PixGateway(IHttpClientFactory factory,IConfiguration cfg,ILogger<PixGateway> logger) {
 public bool Enabled=>!string.IsNullOrWhiteSpace(cfg["MercadoPago:AccessToken"]);
 private HttpClient Client(){var h=factory.CreateClient();h.BaseAddress=new Uri("https://api.mercadopago.com/");h.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",cfg["MercadoPago:AccessToken"]);return h;}
 public async Task<(bool ok,string? error,string? code,string? qr,string? paymentId)> CreatePixAsync(CustomerOrder order,string buyerEmail,CancellationToken ct) {
  if(order.IsDemo||order.PaymentMethod!="pix")return(false,"Pedidos de demonstração não geram cobrança real.",null,null,null);
  if(!Enabled)return (false,"PIX indisponível: credenciais do provedor não configuradas.",null,null,null);
  var payload=new{transaction_amount=order.Total,description=$"INOV ELAS - pedido {order.Id}",payment_method_id="pix",payer=new{email=buyerEmail},external_reference=order.Id.ToString(),notification_url=cfg["MercadoPago:WebhookUrl"]};
  using var h=Client();using var req=new HttpRequestMessage(HttpMethod.Post,"v1/payments"){Content=new StringContent(JsonSerializer.Serialize(payload),Encoding.UTF8,"application/json")};
  req.Headers.Add("X-Idempotency-Key",order.Id.ToString());
  using var res=await h.SendAsync(req,ct);string body=await res.Content.ReadAsStringAsync(ct);
  if(!res.IsSuccessStatusCode){logger.LogError("Falha gateway Pix: HTTP {Code}, {Body}",res.StatusCode,body.Length>400?body[..400]:body);return(false,"Gateway recusou a criação da cobrança",null,null,null);}
  using var d=JsonDocument.Parse(body);var root=d.RootElement;
  var id=root.GetProperty("id").ToString();
  if(!root.TryGetProperty("point_of_interaction",out var interaction)||!interaction.TryGetProperty("transaction_data",out var poi))return(false,"Cobrança não disponibilizou um código PIX válido",null,null,null);
  return (true,null,poi.GetProperty("qr_code").GetString(),poi.TryGetProperty("qr_code_base64",out var q)?q.GetString():null,id);
 }
 public async Task<(string status,string? reference,decimal amount)?> FetchPaymentAsync(string paymentId,CancellationToken ct) {
  if(!Enabled||!long.TryParse(paymentId,out _))return null;
  using var h=Client();using var res=await h.GetAsync($"v1/payments/{paymentId}",ct);
  if(!res.IsSuccessStatusCode){logger.LogWarning("Consulta gateway falhou para pagamento {Id}",paymentId);return null;}
  using var d=JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));var x=d.RootElement;
  return (x.GetProperty("status").GetString()??"",x.TryGetProperty("external_reference",out var reference)?reference.GetString():null,x.GetProperty("transaction_amount").GetDecimal());
 }
 public async Task<bool> ReconcileAsync(AppDb db,string paymentId,CancellationToken ct){
  var remote=await FetchPaymentAsync(paymentId,ct);if(remote==null||remote.Value.reference==null)return false;
  if(!Guid.TryParse(remote.Value.reference,out var orderId))return false;
  await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted,ct);
  await V3Routes.LockOrderAsync(db,orderId);
  var order=await db.Orders.FirstOrDefaultAsync(x=>x.Id==orderId&&x.ExternalPaymentId==paymentId,ct);
  if(order==null)return false;
  await db.Entry(order).ReloadAsync(ct);
  if(order.IsDemo||order.PaymentMethod!="pix"||order.ExternalPaymentId!=paymentId||order.Total!=remote.Value.amount)return false;
  if(remote.Value.status=="approved"&&order.Status=="pending") {order.Status="paid";order.PaidAt=DateTime.UtcNow;await db.SaveChangesAsync(ct);}
  else if(new[]{"cancelled","rejected","refunded"}.Contains(remote.Value.status) && order.Status=="pending") {order.Status="payment_failed";await db.SaveChangesAsync(ct);}
  await tx.CommitAsync(ct);return true;
 }
}
