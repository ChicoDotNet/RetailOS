"use strict";
(async () => {
 const status = document.getElementById("load-status");
 try {
  const response = await fetch("../tokens.json", {cache:"no-store"});
  if (!response.ok) throw Error("tokens unavailable");
  const t = await response.json(), root = document.documentElement;
  const theme = document.getElementById("theme"), density = document.getElementById("density");
  const system = matchMedia("(prefers-color-scheme: dark)");
  function apply() {
   const selected = theme.value === "system" ? (system.matches ? "dark" : "light") : theme.value;
   root.style.colorScheme = selected;
   for (const [k,v] of Object.entries(t.themes[selected])) root.style.setProperty("--"+k,v);
   for (const s of t.spacing) root.style.setProperty("--s"+s,s+"px");
   for (const [k,v] of Object.entries(t.typography)) root.style.setProperty(k==="family"?"--font":"--"+k,k==="family"?v:v+"px");
   root.style.setProperty("--radius",t.radius.large+"px");
   root.style.setProperty("--control-radius",t.radius.medium+"px");
   root.style.setProperty("--control-height",t.density[density.value]+"px");
  }
  theme.addEventListener("change",apply); density.addEventListener("change",apply); system.addEventListener("change",apply); apply();
  const states = document.getElementById("states");
  for (const s of Object.values(t.states)) {
   const card = document.createElement("article"), title=document.createElement("h3"), body=document.createElement("p");
   title.className="status-title"; title.style.setProperty("--tone","var(--"+s.tone+")"); title.textContent=s.label; body.textContent=s.description;
   card.append(title,body); states.append(card);
  }
  document.getElementById("apply").addEventListener("click",()=>{
   const field=document.getElementById("amount"), output=document.getElementById("feedback");
   const valid=field.value!=="" && field.validity.valid && Number.isFinite(field.valueAsNumber);
   field.setAttribute("aria-invalid",String(!valid));
   output.textContent=valid?"Importe válido. No se registró ninguna venta.":"Ingresa un importe no negativo con hasta dos decimales.";
   if(!valid)field.focus();
  });
  const details=document.getElementById("details"), panel=document.getElementById("detail-panel");
  details.addEventListener("click",()=>{panel.hidden=!panel.hidden;details.setAttribute("aria-expanded",String(!panel.hidden));details.textContent=panel.hidden?"Ver desglose":"Ocultar desglose";});
  status.hidden=true; document.getElementById("main").hidden=false;
 }catch(e){status.textContent="No se pudo cargar el sistema visual. Abre la referencia mediante un servidor HTTP local (consulta design/README.md).";}
})();
