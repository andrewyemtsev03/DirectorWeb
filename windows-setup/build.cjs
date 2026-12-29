const fs = require('node:fs');
const path = require('node:path');
const {execFileSync} = require('node:child_process');
const digest = file => require('node:crypto').createHash('sha256').update(fs.readFileSync(file)).digest('hex');
process.chdir(__dirname);
fs.mkdirSync('.cache',{recursive:true});
process.env.TEMP = process.env.TMP = path.resolve('.cache');
const run = (exe,...args) => execFileSync(exe,args,{stdio:'inherit',windowsHide:true});
const zip = '.cache/app.zip';
if (!fs.existsSync(zip)) {
  run('curl.exe','-fLsS','--proto','=https','https://github.com/andrewyemtsev03/Director/releases/download/v2.1.4/Director-AI-Windows.zip','-o',zip+'.part');
  fs.renameSync(zip+'.part',zip);
}
if (digest(zip)!=='8cb731a3f15cbe81a8d319690c543fd1afa0d62006bbf32c5c0ece905c1e6d85')
  throw Error('Unexpected archive. Check the release and remove .cache/app.zip before retrying.');
run('tar.exe','-xf',zip,'-C','.cache','--strip-components','2',...['ico','png','svg'].map(ext=>'Director-AI/web/director.'+ext));
const svg = file=>fs.readFileSync(file,'utf8').replaceAll('\r','');
if(svg('.cache/director.svg')!==svg('../site/logo.svg')) throw Error('Artwork mismatch');
const compile = (...args)=>run(path.join(process.env.WINDIR,'Microsoft.NET/Framework64/v4.0.30319/csc.exe'),
  '/nologo','/optimize+','/codepage:65001','/r:System.IO.Compression.dll','/resource:.cache\\app.zip,payload',
  '/resource:.cache\\director.png,mark','/win32icon:.cache\\director.ico',...args,'Setup.cs','Maintenance.cs','Window.cs','Packages.cs','PrivateRuntime.cs');
compile('/target:winexe','/out:Director-AI-Setup.exe');
console.log('Setup SHA256',digest('Director-AI-Setup.exe'));
if(process.argv.includes('--test')) {
  compile('/target:exe','/out:.cache\\Checks.exe','/main:Checks','Checks.cs');
  compile('/target:winexe','/out:.cache\\rebuild.exe');
  const temp=fs.mkdtempSync(path.resolve('.cache/junction-'));
  const junction=path.join(temp,'linked');
  fs.mkdirSync(path.join(temp,'original'));
  try {
    fs.symlinkSync(path.join(temp,'original'),junction,'junction');
    run(path.resolve('.cache/Checks.exe'),process.execPath,junction,...process.argv.slice(2));
  } finally {
    if(fs.existsSync(junction)) fs.unlinkSync(junction);
    fs.rmdirSync(path.join(temp,'original'));
    fs.rmdirSync(temp);
  }
}
