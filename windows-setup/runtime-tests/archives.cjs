// Optional integration fixtures. Verify against both the official list and the compiled pins.
const fs = require('node:fs'), crypto = require('node:crypto'), zlib = require('node:zlib');
const hash = data => crypto.createHash('sha256').update(data).digest('hex');
const base = 'https://nodejs.org/dist/v26.15.1/';
async function get(file) {
  const response = await fetch(base+file,{redirect:'error'});
  if(!response.ok) throw Error('HTTP '+response.status);
  return Buffer.from(await response.arrayBuffer());
}
(async()=>{
  process.chdir(__dirname);
  fs.mkdirSync('.cache',{recursive:true});
  const sums = (await get('SHASUMS256.txt')).toString();
  for(const arch of ['x64','arm64']){
    const prefix = 'node-v26.15.1-win-'+arch+'/', file = prefix.slice(0,-1)+'.zip';
    const buf = await get(file), digest = hash(buf);
    if(!sums.split(/\r?\n/).includes(digest+'  '+file) || !fs.readFileSync('../PrivateRuntime.cs','utf8').includes(digest)) throw Error('Archive checksum mismatch');
    fs.writeFileSync('.cache/'+arch+'.zip',buf);
    // Independent tree digest from the pinned non-ZIP64 release archives.
    const u32=i=>buf.readUInt32LE(i), u16=i=>buf.readUInt16LE(i);
    const end=buf.lastIndexOf(Buffer.from('504b0506','hex')), rows=[];
    let p=u32(end+16);
    for(let j=0;j<u16(end+10);j++){
      if(u32(p)!==0x02014b50) throw Error('Bad central directory');
      const path=buf.toString('utf8',p+46,p+46+u16(p+28));
      if(!path.startsWith(prefix)) throw Error(path);
      if(!path.endsWith('/')){
        const offset=u32(p+42), start=offset+30+u16(offset+26)+u16(offset+28);
        const bytes=buf.subarray(start,start+u32(p+20));
        const body=u16(p+10)===8?zlib.inflateRawSync(bytes):bytes;
        if(body.length!==u32(p+24)) throw Error(path);
        rows.push(path.slice(prefix.length)+'\t'+hash(body)+'\n');
      }
      p+=46+u16(p+28)+u16(p+30)+u16(p+32);
    }
    console.log(arch,rows.length,digest,hash(rows.sort().join('')));
  }
})().catch(e=>{console.error(e);process.exitCode=1});
