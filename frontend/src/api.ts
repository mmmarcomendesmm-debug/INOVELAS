export type User={id:string;name:string;email:string;role:string;username?:string;isDemo?:boolean};
export type AppConfig={pixEnabled:boolean;demoEnabled:boolean;demoNotice?:string;demoStats?:{providers:number;professionals:number;customers:number};paymentMode?:string};
export type StaffMember={id:string;companyId:string;name:string;title:string;relationship:string;skills:string;gender:string;imageUrl:string;biography:string;availability:string;active:boolean};
export type PortfolioItem={id:string;companyId:string;staffMemberId?:string|null;title:string;description:string;mediaType:'image'|'video';mediaUrl:string};
export type Company={isDemo?:boolean;operatorName?:string;id:string;cnpj?:string;name:string;cnae:string;activity:string;category:string;region:string;neighborhood:string;city:string;state:string;description:string;imageUrl:string;ownerStatus:string;ratingAverage?:number;reviewCount?:number;listingCount?:number;fromPrice?:number|null;reviewStatus?:string;isPublished?:boolean;contactEmail?:string|null;contactPhone?:string|null;contactPublic?:boolean};
export type Listing={id:string;companyId:string;name:string;description:string;kind:'product'|'service';price:number;stock:number|null;imageUrl:string;active:boolean};
export type Order={isDemo?:boolean;paymentReceiptId?:string|null;paymentReceiptName?:string;paymentReceiptUploadedAt?:string|null;paymentEvidenceStatus?:'none'|'submitted'|'confirmed';id:string;companyId:string;buyerId:string;status:string;paymentMethod:string;demoPaymentMethod?:string;total:number;createdAt:string;paidAt?:string|null;pixCode:string;pixQrBase64:string;lines:{id:string;name:string;quantity:number;unitPrice:number}[]};
export type Appointment={id:string;companyId:string;buyerId:string;listingId:string;orderId?:string|null;scheduledAt:string;status:string;notes:string;companyName?:string;companyImageUrl?:string;serviceName?:string;price?:number;clientName?:string};
export type Claim={id:string;companyId:string;userId:string;status:string;createdAt:string};
const TOKEN='inovelas_token';
export function getToken(){return sessionStorage.getItem(TOKEN)}
export function setToken(token:string){sessionStorage.setItem(TOKEN,token)}
export function clearToken(){sessionStorage.removeItem(TOKEN)}
export async function api<T=unknown>(path:string,options:RequestInit={}):Promise<T>{
 const token=getToken();const headers:Record<string,string>={...(options.body instanceof FormData?{}:{'Content-Type':'application/json'}),...(options.headers as Record<string,string>||{})};
 if(token)headers['Authorization']='Bearer '+token;
 let response:Response;
 try{response=await fetch(path,{...options,headers});}catch{throw new Error('Não foi possível conectar ao servidor. Verifique a conexão.');}
 if(!response.ok){let error='Falha na solicitação';try{const value=await response.json();error=value.error||value.title||value.message||error;}catch{}
  if(response.status===401){if(path==='/api/auth/login')throw new Error('Login ou senha incorretos. Confira os dados de acesso.');if(token&&getToken()===token){clearToken();window.dispatchEvent(new Event('inovelas:session-expired'));}throw new Error('Sua sessão expirou. Faça login novamente.');}
  if(response.status===403)throw new Error('Operação não autorizada para esta conta.');
  throw new Error(error+' (HTTP '+response.status+')');
 }
 if(response.status===204)return undefined as T;
 const type=response.headers.get('content-type')||'';return type.includes('json')?await response.json() as T:await response.text() as T;
}
export const post=<T=unknown>(p:string,data:unknown)=>api<T>(p,{method:'POST',body:JSON.stringify(data)});
export const put=<T=unknown>(p:string,data:unknown)=>api<T>(p,{method:'PUT',body:JSON.stringify(data)});
export const del=<T=unknown>(p:string)=>api<T>(p,{method:'DELETE'});
export const money=(v:number)=>new Intl.NumberFormat('pt-BR',{style:'currency',currency:'BRL'}).format(v||0);
export const when=(s:string)=>new Date(s).toLocaleString('pt-BR',{dateStyle:'short',timeStyle:'short'});
export const statusLabel=(s:string)=>({pending:'Pendente',paid:'Pago',payment_failed:'Pagamento não aprovado',confirmed:'Confirmado',fulfilled:'Concluído',cancelled:'Cancelado',requested:'Solicitado',in_progress:'Em andamento',completed:'Finalizado',rejected:'Recusado',approved:'Aprovado',review:'Em revisão',selected:'Na seleção inicial',unclaimed:'Sem gestora confirmada'} as Record<string,string>)[s]||s;
