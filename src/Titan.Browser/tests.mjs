import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {Tasks} from './tasks.mjs';
const browser=await chromium.launch({channel:'msedge',headless:true,chromiumSandbox:true,args:['--disable-background-networking']});
try{
 const ctx=await browser.newContext({serviceWorkers:'block'});
 await ctx.route('**/*',r=>r.fulfill({contentType:'text/html;charset=utf-8',body:'<main>Mock only</main>'}));
 const t=new Tasks(ctx);
 for(const site of ['amazon','swiggy']){
  const page=await t.page(site);
  const card=site==='amazon'?'data-component-type="s-search-result" data-asin="sample"':'data-testid="dish-card"';
  await page.route('**/*',route=>route.fulfill({contentType:'text/html;charset=utf-8',body:`<section ${card}><h2>Demo tea</h2><div>₹70</div><button onclick="this.innerText='Added'">Add</button></section>`}));
  const search=()=>t.run({op:'search',site,query:'tea'});
  const res=await search();
  assert.ok(res.detail.includes('Demo tea'));
  await page.locator('h2').evaluate(e=>e.innerText='Different');
  await assert.rejects(t.run({op:'pick',site,index:0}));
  assert.equal(await page.locator('button').innerText(),'Add');
  await search();
  await t.run({op:'pick',site,index:0});
  assert.equal(await page.locator('button').innerText(),'Added');
  await page.goto(new URL('/checkout/review',page.url()).href);
  await page.setContent(`<div data-testid="${site==='amazon'?'item-title':'cart-item-name'}">Tea</div>
    <div data-testid="quantity">1</div><div data-testid="delivery-address">Test street</div>
    <div data-testid="payment-method">COD</div><div data-testid="order-total" id="amount">₹70</div>
    <button onclick="history.replaceState({},'','/order-confirmation');document.body.innerText='Order placed'">Place order</button>`);
  const review=()=>t.run({op:'review',site});
  const expired=await review();
  t.pending.until=0;
  await assert.rejects(t.run({op:'commit',id:expired.id}));
  const initial=await review();
  assert.ok(initial.summary.includes('70'));
  await page.locator('#amount').evaluate(e=>e.innerText='₹80');
  await assert.rejects(t.run({op:'commit',id:initial.id}));
  const checked=await review();
  assert.ok(checked.summary.includes('80'));
  assert.ok((await t.run({op:'commit',id:checked.id})).verified);
  await assert.rejects(t.run({op:'commit',id:checked.id}));
 }
 const site='whatsapp',p=await t.page(site);
 await p.setContent(`<div id="side"><input type="text"></div><div id="pane-side"><span title="Demo">Demo</span></div>
 <div id="main"><header><span title="Demo">Demo</span></header>
 <footer><div contenteditable="true" role="textbox" id="draft"></div>
 <button aria-label="Send" onclick="let e=document.createElement('div');e.className='message-out';e.innerText=draft.innerText;draft.innerText='';this.parentNode.append(e)">Send</button></footer></div>`);
 const prepare=()=>t.run({op:'message',site,name:'Demo',body:'नमस्ते'});
 const first=await prepare();
 assert.equal(await p.locator('#draft').innerText(),'');
 await p.locator('header span').evaluate(e=>e.title='Other');
 await assert.rejects(t.run({op:'commit',id:first.id}));
 await p.locator('header span').evaluate(e=>e.title='Demo');
 const second=await prepare();
 assert.ok((await t.run({op:'commit',id:second.id})).verified);
 await assert.rejects(t.run({op:'commit',id:second.id}));
 assert.equal(await p.locator('.message-out').count(),1);
 console.log('Passed mock Amazon, Swiggy, WhatsApp, stale and replay checks.');
} finally {await browser.close();}
