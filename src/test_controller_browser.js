// Exercise the app's fixed browser-navigation script against a minimal DOM.
// No credentials, live sites, browser access, or OS input are used here.
const assert = require('assert');
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const source = fs.readFileSync(path.join(__dirname, 'AeroGuide.cs'), 'utf8');
const match = source.match(/PadWebScript=@"([\s\S]*?)";/);
assert(match, 'browser controller script must be present');
const script = match[1];
let document, scroll = 0;
class Element {
  constructor(x,y,w,h) { this.rect={left:x,top:y,right:x+w,bottom:y+h,width:w,height:h}; this.attrs={}; this.clicks=0; this.removed=false; }
  getBoundingClientRect(){return this.rect;}
  getAttribute(k){return this.attrs[k]??null;}
  setAttribute(k,v){this.attrs[k]=v;}
  removeAttribute(k){delete this.attrs[k];}
  focus(){document.activeElement=this;}
  click(){this.clicks++;}
  remove(){this.removed=true;}
}
const a = new Element(10,10,100,35);
const b = new Element(180,10,100,35);
const c = new Element(10,100,100,35);
const offscreen = new Element(1000,1000,100,35);
const items = [a,b,c,offscreen];
let style=null;
const marked=()=>items.filter(e=>e.getAttribute('data-aeroguide-pad-focus'));
document={
  activeElement:null,
  querySelectorAll:q=>q.startsWith('[')&&q.includes('data-aeroguide-pad-focus')?marked():items,
  querySelector:q=>marked()[0]||null,
  getElementById:id=>style&&!style.removed?style:null,
  createElement:()=>new Element(0,0,0,0),
  head:{appendChild:e=>{style=e;}}
};
const context={document,innerWidth:400,innerHeight:200,getComputedStyle:()=>({display:'block',visibility:'visible'}),window:{scrollBy:(_x,y)=>{scroll+=y;}}};
function run(action){vm.runInNewContext(script+'('+JSON.stringify(action)+')',context);}
run('start');assert.strictEqual(marked()[0],a);
run('right');assert.strictEqual(marked()[0],b);
run('select');assert.strictEqual(b.clicks,1);
run('left');assert.strictEqual(marked()[0],a);
run('down');assert.strictEqual(marked()[0],c);
run('scrollDown');assert(scroll>0);
run('clear');assert.strictEqual(marked().length,0);assert(style.removed);
console.log('PASS: controller browser script focuses visible controls, moves spatially, activates, scrolls and clears its focus highlight');
