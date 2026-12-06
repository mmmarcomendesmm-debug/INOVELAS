import {useEffect,useState} from 'react';
import {Copy,QrCode,RefreshCcw} from 'lucide-react';
import {QRCodeSVG} from 'qrcode.react';
import {api,money} from './api';

export const demoPaymentChoices=[
 {value:'pix',label:'Pix de demonstração',description:'Gera QR Code de teste e código para copiar após a contratação'},
 {value:'card_on_delivery',label:'Cartão no atendimento',description:'Simulação de pagamento à prestadora; sem informar dados de cartão'},
 {value:'cash',label:'Dinheiro no atendimento',description:'Registra a escolha e permite testar a confirmação do recebimento'},
 {value:'arrange',label:'Combinar com a prestadora',description:'A forma de recebimento será combinada na conversa do pedido'}
] as const;
export type DemoPaymentMethod=typeof demoPaymentChoices[number]['value'];
export const demoPaymentLabel=(method?:string)=>demoPaymentChoices.find(choice=>choice.value===(method||'pix'))?.label||'Pagamento de demonstração';

type PaymentCode={id:string;total:number;status:string;isDemo:boolean;paymentMethod:string;code:string;notice:string};
type Notify=(message:string,type?:'error'|'success')=>void;

export function DemoPaymentCode({orderId,notify}:{orderId:string;notify:Notify}){
 const [data,setData]=useState<PaymentCode|null>(null),[error,setError]=useState(''),[attempt,setAttempt]=useState(0);
 useEffect(()=>{
  let active=true;setData(null);setError('');
  api<PaymentCode>(`/api/orders/${orderId}/demo-payment-code`).then(result=>{if(active)setData(result)}).catch(err=>{if(active)setError((err as Error).message)});
  return()=>{active=false};
 },[orderId,attempt]);
 const copy=async()=>{if(!data)return;try{await navigator.clipboard.writeText(data.code);notify('Código de teste copiado. Ele não realiza pagamento bancário.')}catch{notify('Não foi possível copiar automaticamente. Selecione o código de teste exibido.','error')}};
 return <section className="demo-payment-code" aria-label="QR Code de pagamento demonstrativo">
  <div className="demo-code-heading"><QrCode size={21}/><div><h4>QR Code de teste</h4><p>Pix de demonstração · sem movimentar dinheiro</p></div></div>
  {error?<div role="alert"><div className="error-box">{error}</div><button type="button" className="button outline small" onClick={()=>setAttempt(x=>x+1)}><RefreshCcw size={15}/> Tentar gerar novamente</button></div>:data?<>
   <div className="demo-qr-display"><QRCodeSVG value={data.code} size={220} level="M" marginSize={4} role="img" aria-label="QR Code de teste deste pedido" title="Demonstração INOV ELAS — sem valor financeiro"/><strong>{money(data.total)}</strong><small>Pedido #{data.id.slice(0,8).toUpperCase()}</small></div>
   <p className="demo-code-notice">Este QR Code pode ser lido para conferir o pedido de teste. Não é aceito para pagamento em aplicativos bancários.</p>
   <label className="field"><span>Código demonstrativo para copiar</span><textarea rows={3} readOnly value={data.code} onFocus={event=>event.target.select()}/></label>
   <button type="button" className="button outline full" onClick={copy}><Copy size={16}/> Copiar código de teste</button>
  </>:<p className="muted" role="status">Gerando QR Code de demonstração…</p>}
 </section>;
}
