const http = require("http");
function get(url){return new Promise((res,rej)=>{http.get(url,r=>{let d="";r.on("data",c=>d+=c);r.on("end",()=>res({status:r.statusCode,type:r.headers["content-type"],len:d.length,head:d.slice(0,80)}));}).on("error",rej);});}
(async()=>{
  for (const u of ["/app.css","/bootstrap/bootstrap.min.css","/EduQuest.Web.styles.css","/auth.css"]) {
    const r = await get("http://127.0.0.1:5069"+u);
    console.log(u, r.status, r.type, r.len);
  }
})();
