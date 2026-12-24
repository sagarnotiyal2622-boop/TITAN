import {createHash, randomUUID} from 'node:crypto';

const home = {whatsapp:'https://web.whatsapp.com/', amazon:'https://www.amazon.in/', swiggy:'https://www.swiggy.com/'};
const clean = s => s.normalize('NFC').trim().replace(/\s+/g,' ');
function requireThat(ok, why) { if (!ok) throw new Error(why); }
const digest = value => createHash('sha256').update(JSON.stringify(value)).digest('hex');
function valid(page, site) {
  const u = new URL(page.url());
  requireThat(u.protocol === 'https:' && !u.port && !u.username && !u.password &&
    [new URL(home[site]).hostname, ...(site === 'whatsapp' ? [] : [site === 'amazon' ? 'amazon.in' : 'swiggy.com'])].includes(u.hostname),
    'वेबसाइट बदल गई है। दोबारा जाँचें।');
}
async function unique(loc, why) {
  await loc.first().waitFor({state:'visible',timeout:4800}).catch(()=>{});
  requireThat(await loc.count() === 1 && await loc.isVisible(), why);
  return loc;
}
function safeText(s, n) {
  requireThat(typeof s === 'string' && s.trim().length && s.length <= n &&
    !/[\u0000-\u001f\u007f\u202a-\u202e\u2066-\u2069]/.test(s),'नाम या संदेश साफ़ लिखें।');
  return s.trim();
}
const searchBox = '#side [contenteditable=true][role=textbox]:visible, #side input[type=text]:visible';
const writer = '#main footer [contenteditable=true][role=textbox]:visible';
const sendButton = '#main footer button:has([data-icon="send"]):visible, #main footer button[aria-label="Send"]:visible, #main footer [role=button][aria-label="Send"]:visible';
async function recipient(page, name) {
  valid(page,'whatsapp');
  const header=page.locator('#main header');
  const actual=await header.locator('span[title]:visible').first().getAttribute('title',{timeout:3500});
  requireThat(clean(actual || '').toLowerCase() === clean(name).toLowerCase(), 'चैट का नाम मेल नहीं खाता। संदेश नहीं भेजा।');
  const box=await unique(page.locator(writer),'इस चैट में लिखने की जगह नहीं मिली।');
  return box;
}
async function prepareChat(page, name) {
  valid(page,'whatsapp');
  const search=await unique(page.locator(searchBox),'WhatsApp Web में फ़ोन लिंक करें, फिर दोबारा कहें।');
  await search.fill(name);
  await page.waitForTimeout(650);
  const options=page.locator('#pane-side span[title]:visible');
  const find=async()=>options.evaluateAll((els,n)=>els.flatMap((e,i)=>e.title.trim().normalize().toLowerCase()===n?[i]:[]),name.normalize().toLowerCase());
  let matches=await find();
  for(let i=0;i<8 && !matches.length;i++){await page.waitForTimeout(250);matches=await find();}
  requireThat(matches.length===1,'एक ही नाम की ठीक एक चैट चाहिए। WhatsApp में पूरा नाम जाँचें।');
  await options.nth(matches[0]).click();
  const box=await recipient(page,name);
  requireThat(!clean(await box.innerText()),'पहले से लिखा ड्राफ़्ट सुरक्षित रखा गया है। उसे जाँचें।');
}
async function sendChat(page, item) {
  const {name,body}=item;
  const box=await recipient(page,name);
  requireThat(!clean(await box.innerText()),'चैट में दूसरा ड्राफ़्ट है। संदेश नहीं बदला।');
  await box.fill(body);
  const send=await unique(page.locator(sendButton),'भेजने का बटन नहीं मिला। ड्राफ़्ट जाँचें।');
  await recipient(page,name);
  const before=await page.locator('#main .message-out').count();
  const ok=await send.evaluate((button,{name,body})=>{
    const title=document.querySelector('#main header span[title]')?.title;
    const draft=document.querySelector('#main footer [contenteditable=true][role=textbox]');
    if(location.origin!=='https://web.whatsapp.com'||title?.trim().normalize().toLowerCase()!==name.normalize().toLowerCase()||
       draft?.innerText.trim().normalize()!==body.normalize()||!button.isConnected||button.disabled||!button.getClientRects().length) return false;
    button.click(); return true;
  },{name,body});
  requireThat(ok,'नाम या मैसेज बदल गया। भेजा नहीं गया।');
  const confirmed=await page.waitForFunction(({before,body})=>{
    const out=document.querySelectorAll('#main .message-out');
    return out.length>before && out[out.length-1].innerText.includes(body) && !document.querySelector('#main footer [contenteditable=true]')?.innerText.trim();
  },{before,body},{timeout:4500}).then(()=>true,()=>false);
  return {ok:true, verified:confirmed, message:confirmed?'संदेश WhatsApp की चैट में दिख रहा है।':'भेजने का बटन दबाया गया। पुष्टि नहीं मिली। दोबारा भेजने से पहले चैट देखें।'};
}

// Recompute in one browser task at approval time, immediately before the single final click.
function orderSnapshot({site,expected}) {
  const visible = e=>e && e.getClientRects().length && getComputedStyle(e).visibility!=='hidden';
  const nodes = sel=>[...document.querySelectorAll(sel)].filter(visible);
  const txt = e=>(e?.innerText||e?.value||e?.getAttribute('aria-label')||'').trim().replace(/\s+/g,' ');
  const select = list=>list.map(s=>nodes(s)).find(a=>a.length)||[];
  const amazon=site==='amazon';
  if (location.protocol!=='https:'||location.port||!(amazon ? /^(www\.)?amazon\.in$/ : /^(www\.)?swiggy\.com$/).test(location.hostname)) return null;
  if (!(amazon ? /\/(checkout|gp\/buy|gp\/checkout)\// : /\/(checkout|cart|payment)(\/|$)/).test(location.pathname)) return null;
  const buttons=nodes('button, input[type=submit], input[type=image], [role=button]').filter(e=>
    /^(?:place (?:your )?order(?: and pay)?|place order & pay|pay (?:₹|rs\.?)\s*[\d,.]+|ऑर्डर दें)$/i.test(txt(e)||e.alt||'') &&
    !e.disabled && e.getAttribute('aria-disabled')!=='true');
  const items=select(amazon ? ['[data-testid="item-title"]','.checkout-item-title','.item-title','.shipment .a-truncate-full','.shipment .a-link-normal.a-text-bold','[id^="item-title"]'] :
    ['[data-testid="cart-item-name"]','[data-testid="item-name"]','[data-testid="cart-item"]','[class*="cartItemName"]']);
  const address=select(['[data-testid="delivery-address"]','#address-book-entry-0','#shipping-address','#addressChangeLinkId + div','.displayAddressUL','[class*="addressText"]']);
  const payment=select(['[data-testid="payment-method"]','#payment-information','#payment-method','#payment-method-section','.payment-method','[class*="paymentMode"]']);
  const qty=select(['[data-testid="quantity"]','.item-quantity','[name^="quantity"]','[class*="quantity"]']);
  const totals=select(['[data-testid="order-total"]','#subtotals-marketplace-table .grand-total-price','.grand-total-price','#orderTotal','[class*="totalPayable"]']);
  const money=/(?:₹|INR|Rs\.?)\s*([\d,]+(?:\.\d{1,2})?)/gi;
  let amounts=totals.flatMap(e=>[...txt(e).matchAll(money)].map(m=>m[1]));
  if (!amounts.length) amounts=[...document.body.innerText.matchAll(/(?:order total|total payable|to pay|grand total)\s*:?\s*(?:₹|INR|Rs\.?)\s*([\d,]+(?:\.\d{1,2})?)/gi)].map(m=>m[1]);
  const rupees=Number(amounts[0]?.replaceAll(',',''));
  if(buttons.length!==1 || !items.length || items.length>8 || address.length!==1 || payment.length!==1 ||
     qty.length!==items.length || amounts.length!==1 || !Number.isFinite(rupees) || rupees<=0) return null;
  const rows=items.map((e,i)=>({name:txt(e),count:(qty[i].value||txt(qty[i])).replace(/^(?:qty|quantity)\s*:?\s*/i,'')}));
  if(rows.some(r=>!r.name || !/^[1-9]\d?$/.test(r.count))) return null;
  const info={site,href:location.href,rows,address:txt(address[0]),payment:txt(payment[0]),total:rupees,button:txt(buttons[0])};
  if(!info.address||!info.payment||info.address.length>400||info.payment.length>160)return null;
  const shown=info.button.match(/₹\s*([\d,.]+)/);
  if(shown && Number(shown[1].replaceAll(',',''))!==rupees)return null;
  if(expected) {
    if(JSON.stringify(info)!==JSON.stringify(expected)) return null;
    buttons[0].click();
  }
  return info;
}

export class Tasks {
  constructor(context) {this.context=context;this.pages=new Map();this.pending=null;this.results=null;}
  async page(site, fresh=true) {
    requireThat(Object.hasOwn(home,site),'Unknown service.');
    let p=this.pages.get(site);
    if(!p||p.isClosed()){
      requireThat(fresh,'पहले TITAN से यह वेबसाइट खोलें।');
      p=await this.context.newPage();this.pages.set(site,p);p.setDefaultTimeout(6500);
      try {await p.goto(home[site],{waitUntil:'domcontentloaded',timeout:18000});} catch(e){this.pages.delete(site);throw e;}
    }
    await p.bringToFront();return p;
  }
  stage(data, summary, detail) {
    const id=randomUUID();
    this.pending={...data,id,until:Date.now()+85000};
    return {ok:true,id,summary,detail,bound:digest(data)};
  }
  async run(req) {
    const {op,site}=req;
    if (op==='commit') {
      const job=this.pending;
      this.pending=null;
      requireThat(job && job.id===req.id && Date.now()<job.until,'अनुमति की अवधि खत्म हो गई। फिर से जाँचें।');
      const p=await this.page(job.site,false); valid(p,job.site);
      if(job.site==='whatsapp')return sendChat(p,job);
      const ordered=await p.evaluate(orderSnapshot,{site:job.site,expected:job.info});
      requireThat(ordered,'कार्ट, कीमत, पता या भुगतान बदल गया। ऑर्डर नहीं किया।');
      const verified=await p.waitForFunction(()=>/thankyou|order-confirmation|order-success/i.test(location.pathname) &&
        /order (?:placed|confirmed)|thank you for your order/i.test(document.body.innerText),null,{timeout:5500}).then(()=>true,()=>false);
      return {ok:true,verified,message:verified?'ऑर्डर की पुष्टि मिली।':'ऑर्डर बटन दबाया। स्थिति वेबसाइट पर जाँचें। दोबारा ऑर्डर न करें।'};
    }
    this.pending=null;
    if(op==='review'){
      const candidates=this.context.pages().filter(page=>{
        try{valid(page,site);return /\/(checkout|gp\/buy|gp\/checkout|cart|payment)(\/|$)/.test(new URL(page.url()).pathname)}catch{return false}
      });
      requireThat(candidates.length===1,'सिर्फ़ एक चेकआउट पेज खुला रखें।');
      this.pages.set(site,candidates[0]);
    }
    const p=await this.page(site,op!=='review' && op!=='pick');
    if(op==='open')return {ok:true,message:'ब्राउज़र खुला है। साइन इन वेबसाइट पर करें।'};
    valid(p,site);
    if(op==='message' && site==='whatsapp'){
      const name=safeText(req.name,70),body=safeText(req.body,350);
      await prepareChat(p,name);
      return this.stage({site,name,body},'WhatsApp · '+name,body);
    }
    requireThat(site==='amazon'||site==='swiggy','Unknown command.');
    if(op==='review'){
      const info=await p.evaluate(orderSnapshot,{site});
      requireThat(info,'कार्ट में आइटम, मात्रा, कुल रकम, पता और भुगतान का तरीका जाँचें। अंतिम ऑर्डर स्क्रीन पर फिर से “ऑर्डर जाँचो” कहें।');
      const title=site+' · ₹'+info.total.toFixed(2);
      const details=info.rows.map(r=>r.count+' × '+r.name).join(' · ')+'\n'+info.address+'\n'+info.payment.replace(/\d(?=(?:[ -]?\d){4})/g,'•');
      requireThat(details.length<=370,'सभी विवरण एक साथ नहीं दिखेंगे। वेबसाइट पर ऑर्डर जाँचें।');
      return this.stage({site,info},title,details);
    }
    if(op==='search'){
      this.results=null;
      const q=encodeURIComponent(safeText(req.query,130));
      await p.goto(home[site]+(site==='amazon'?'s?k=':'search?query=')+q,{waitUntil:'domcontentloaded',timeout:18000});
      valid(p,site);
      const sel=site==='amazon'?'[data-component-type="s-search-result"][data-asin]':'[data-testid="restaurant-menu-item"], [data-testid="normal-dish-item"], [data-testid="dish-card"]';
      const cards=p.locator(sel);
      await cards.first().waitFor({timeout:6000}).catch(()=>{});
      const choices=[];
      for(let i=0;i<Math.min(15,await cards.count()) && choices.length<3;i++){
        const card=cards.nth(i);
        if(!await card.isVisible())continue;
        const label=clean(await card.innerText());
        if(/sponsored|out of stock|unavailable/i.test(label)||!label.includes('₹'))continue;
        const name=await card.locator('h2, [data-testid="item-name"], [role=heading]').first().innerText({timeout:300}).catch(()=>null);
        const price=label.match(/₹\s*[\d,.]+/)?.[0];
        if(!name||!price)continue;
        choices.push({card,label,name:clean(name).slice(0,75),price});
      }
      this.results={site,choices,expires:Date.now()+120000};
      return {ok:true,message:choices.length?'नंबर चुनें, जैसे “कार्ट में पहला जोड़ो”।':'नतीजे खुले हैं। आइटम वेबसाइट पर चुनें।',
        detail:choices.map((v,i)=>(i+1)+'. '+v.name+' · '+v.price).join('\n')};
    }
    if(op==='pick'){
      const list=this.results;this.results=null;
      const choice=list?.choices[req.index];
      requireThat(choice&&list.site===site&&list.expires>Date.now(),'पहले फिर से खोजें।');
      const add=choice.card.getByRole('button',{name:/^(?:add|add to cart)$/i});
      const button=await unique(add,'वेबसाइट पर विकल्प और मात्रा चुनें।');
      requireThat(clean(await choice.card.innerText())===choice.label,'आइटम बदल गया है। दोबारा खोजें।');
      valid(p,site); await button.click();
      return {ok:true,message:'कार्ट जाँचें। पता और भुगतान चुनने के बाद “ऑर्डर जाँचो” कहें। अभी ऑर्डर नहीं किया है।'};
    }
    throw new Error('Unknown task.');
  }
}
