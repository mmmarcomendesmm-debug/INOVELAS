using System.Globalization;

namespace InovElas;

public static class DemoPayments {
 public static readonly string[] Choices={"pix","card_on_delivery","cash","arrange"};
 // Older demo orders and clients did not have a payment subtype. Preserve them.
 public static string Normalize(string? method)=>string.IsNullOrWhiteSpace(method)?"pix":method.Trim();
 public static bool Valid(string paymentMethod,string? demoMethod)=>paymentMethod=="demo"
  ?Choices.Contains(Normalize(demoMethod))
  :string.IsNullOrWhiteSpace(demoMethod);
 public static string Label(string? method)=>Normalize(method) switch {
  "card_on_delivery"=>"Cartão no atendimento (demonstração)",
  "cash"=>"Dinheiro no atendimento (demonstração)",
  "arrange"=>"Combinar com a prestadora (demonstração)",
  _=>"Pix (demonstração)"
 };
 // Deliberately not a BR Code / Pix payload: scanning never initiates a bank payment.
 // Contains only the order identifier and amount already authorized for this viewer.
 public static string Code(CustomerOrder order)=>$"INOVELAS-DEMO|PEDIDO={order.Id:D}|VALOR={order.Total.ToString("F2",CultureInfo.InvariantCulture)}|MOEDA=BRL|SEM-VALOR-FINANCEIRO";
}
