// Run with Node on Windows. Uses a local Chromium browser, no package restore.
import {readFileSync,writeFileSync,readdirSync,mkdirSync} from 'node:fs'
import {execFileSync} from 'node:child_process'
import {fileURLToPath,pathToFileURL} from 'node:url'
import {join,dirname} from 'node:path'
import assert from 'node:assert/strict'
const root=dirname(fileURLToPath(import.meta.url))
process.chdir(root)
mkdirSync('preview',{recursive:true})
mkdirSync('png',{recursive:true})
const browser=process.env.GRAPPLE_BROWSER || join(process.env.ProgramFiles,'Google/Chrome/Application/chrome.exe')
const chrome=(file,...opts)=>execFileSync(browser,['--headless','--disable-gpu','--no-first-run','--no-default-browser-check','--disable-background-networking','--disable-sync','--disable-extensions','--mute-audio','--user-data-dir='+join(root,'preview','browser'),...opts,pathToFileURL(join(root,file.split("#")[0])).href+(file.includes("#")?"#"+file.split("#")[1]:"")],{encoding:'utf8',windowsHide:true,stdio:['ignore','pipe','pipe'],timeout:45000,maxBuffer:24000000})
const files=readdirSync('svg').filter(f=>f.endsWith('.svg'))
const art=files.map(file=>[file,'data:image/svg+xml;base64,'+readFileSync('svg/'+file).toString('base64')])
writeFileSync('preview/raster.html',`<!doctype html><body><script>
Promise.all(${JSON.stringify(art)}.map(async ([file,url])=>{
 const i=new Image();i.src=url;await i.decode()
 const c=document.createElement('canvas'),x=c.getContext('2d')
 c.width=i.width;c.height=i.height;x.drawImage(i,0,0)
 const a=x.getImageData(0,0,c.width,c.height).data
 let pixels=0;for(let j=3;j<a.length;j+=4)if(a[j]) pixels++
 return [file,c.width,c.height,pixels,c.toDataURL().split(',')[1]]
})).then(r=>document.body.innerText=JSON.stringify(r))
</script>`)
const data=JSON.parse(chrome('preview/raster.html','--virtual-time-budget=2500','--dump-dom').match(/<body>(\[.*\])<\/body>/)[1])
assert.equal(data.length,files.length)
for (const [file,w,h,count,bytes] of data){
 assert(count>20 && (count<w*h || h===14))
 writeFileSync('png/'+file.replace('.svg','.png'),Buffer.from(bytes,'base64'))
 console.log(file,w,h,count)
}
if(process.argv.includes('--sprites'))process.exit()
let page=readFileSync('index.html','utf8')
const encode=(path,type)=>'data:'+type+';base64,'+readFileSync(path).toString('base64')
const sprites=Object.fromEntries(files.map(f=>[f.slice(0,-4),encode('png/'+f.replace('.svg','.png'),'image/png')]))
page=page.replace('const embedded = null','const embedded = '+JSON.stringify(sprites))
for(const [key,url] of Object.entries(sprites))page=page.replaceAll('png/'+key+'.png',url)
const video='../A10-hold/preview/review.mp4'
const still='../A10-hold/preview/Review.png'
for (const [path,type] of [[video,'video/mp4'],[still,'image/png'],['../A15-A16-strikes/preview/full-speed.mp4','video/mp4']]) {
 try{const url=encode(path,type);page=page.replaceAll(path,url)}
 catch {console.warn('Optional A10 preview missing',path)}
}
writeFileSync('preview/Grapple.html',page)
const report=chrome('preview/Grapple.html','--virtual-time-budget=1800','--dump-dom')
assert(report.includes('data-check="passed"'),'Interaction tests failed')
console.log('HUD interaction checks passed')
for(const [w,h,state] of [[1366,768,0],[820,640,0],[1280,720,1],[1280,720,2],[1280,720,3]]){
 chrome('preview/Grapple.html#'+state,'--window-size='+w+','+h,'--virtual-time-budget=1400','--screenshot='+join(root,'preview','hud-'+w+(state?'-'+state:'')+'.png'))
}
