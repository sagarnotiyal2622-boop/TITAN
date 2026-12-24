import {chromium} from 'playwright-core';
import {createInterface} from 'node:readline';
import {Tasks} from './tasks.mjs';
let ctx,tasks;
for await(const line of createInterface({input:process.stdin})){
 let req;
 try{
  req=JSON.parse(line);
  if(!ctx){
   if(req.op==='commit')throw Error('अनुमति समाप्त हो गई।');
   ctx=await chromium.launchPersistentContext(process.argv[2],{channel:'msedge',headless:false,chromiumSandbox:true,acceptDownloads:false,viewport:null});
   tasks=new Tasks(ctx);
   ctx.once('close',()=>{ctx=tasks=null});
  }
  console.log(JSON.stringify(await tasks.run(req)));
 }catch(e){
  const reason=e.message.split('\n')[0];
  console.log(JSON.stringify({ok:false,message:/^[\u0900-\u097f]|^WhatsApp Web/.test(reason)?reason:req?.op==='commit'?'वेबसाइट पर स्थिति जाँचें। दोबारा कोशिश करने से पहले पुष्टि करें।':'Edge में साइन इन और पेज जाँचें।'}));
 }
}
await ctx?.close();
