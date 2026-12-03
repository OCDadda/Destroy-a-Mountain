namespace DestroyAMountain.Integrations
{
    /// <summary>
    /// Browser-source overlay for OBS (transparent background). Polls /api/v1/state with the token from its own URL.
    /// All viewer-provided text is inserted with textContent (never innerHTML).
    /// </summary>
    internal static class OverlayPage
    {
        public const string Html = @"<!doctype html>
<html><head><meta charset=""utf-8""><title>Destroy a Mountain overlay</title>
<style>
html,body{margin:0;background:transparent;font-family:Segoe UI,Arial,sans-serif;color:#fff}
#box{margin:16px;padding:14px 18px;background:rgba(10,14,22,.72);border-radius:14px;width:420px}
#count{font-size:38px;font-weight:800;letter-spacing:.5px}
#bar{height:10px;background:rgba(255,255,255,.15);border-radius:5px;margin:8px 0 10px}
#fill{height:10px;background:linear-gradient(90deg,#f6b73c,#ff5d3a);border-radius:5px;width:0}
.small{font-size:14px;opacity:.85}
ul{list-style:none;padding:0;margin:8px 0 0}
li{font-size:16px;padding:2px 0;text-shadow:0 1px 2px #000}
h3{font-size:14px;margin:12px 0 2px;opacity:.8;text-transform:uppercase}
#paused{color:#ff6b6b;font-weight:700;display:none}
</style></head><body><div id=""box"">
<div class=""small"" id=""mountain""></div>
<div id=""count"">…</div><div id=""bar""><div id=""fill""></div></div>
<div class=""small"" id=""viewers""></div><div id=""paused"">PAUSED</div>
<ul id=""recent""></ul><h3 id=""topTitle"">Top</h3><ul id=""top""></ul>
</div><script>
var token=new URLSearchParams(location.search).get('token')||'';
function fmt(n){return Number(n||0).toLocaleString();}
function fill(id,items,f){var ul=document.getElementById(id);ul.textContent='';items.forEach(function(x){var li=document.createElement('li');li.textContent=f(x);ul.appendChild(li);});}
function tick(){fetch('/api/v1/state?token='+encodeURIComponent(token),{cache:'no-store'}).then(function(r){return r.json();}).then(function(s){
document.getElementById('mountain').textContent=s.Mountain||'';
document.getElementById('count').textContent=fmt(s.Remaining);
document.getElementById('fill').style.width=Math.max(0,Math.min(100,s.Percent||0))+'%';
document.getElementById('viewers').textContent='-'+fmt(s.DestroyedByViewers)+'  /  +'+fmt(s.AddedByViewers);
document.getElementById('paused').style.display=s.Paused?'block':'none';
fill('recent',(s.Recent||[]).slice(-6).reverse(),function(x){return x;});
fill('top',(s.Top||[]).slice(0,5),function(v,i){return v.Name+' — '+fmt(v.Destroyed);});
}).catch(function(){});}
setInterval(tick,700);tick();
</script></body></html>";
    }
}
