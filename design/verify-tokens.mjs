import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
const t=JSON.parse(await readFile(new URL('./tokens.json',import.meta.url),'utf8'));
const lum=h=>{assert.match(h,/^#[0-9A-Fa-f]{6}$/);const v=h.slice(1).match(/../g).map(x=>parseInt(x,16)/255).map(x=>x<=.04045?x/12.92:((x+.055)/1.055)**2.4);return .2126*v[0]+.7152*v[1]+.0722*v[2];};
const contrast=(a,b)=>(Math.max(lum(a),lum(b))+.05)/(Math.min(lum(a),lum(b))+.05);
const pairs=[["foreground","surface",4.5],["foreground","background",4.5],["muted","surface",4.5],["muted","background",4.5],["accentText","accent",4.5],["accent","surface",4.5],["success","surface",4.5],["warning","surface",4.5],["danger","surface",4.5],["border","surface",3],["focus","surface",3],["focus","background",3]];
for(const name of ['light','dark']){const theme=t.themes[name]; for(const [a,b,min] of pairs){const value=contrast(theme[a],theme[b]);assert.ok(value>=min,name+' '+a+'/'+b+' '+value.toFixed(2));console.log(name+' '+a+'/'+b+' '+value.toFixed(2));}}
for(const key of ['ready','loading','empty','success','warning','error','offline','denied','unavailable','uncertain']){const state=t.states[key];assert.ok(state.label.trim());assert.ok(state.description.trim());for(const theme of Object.values(t.themes))assert.ok(contrast(theme[state.tone],theme.surface)>=4.5);}
for(const value of Object.values(t.density))assert.ok(value>=24);
assert.ok(t.density.touch>=44);
console.log('Design token contract passed.');
