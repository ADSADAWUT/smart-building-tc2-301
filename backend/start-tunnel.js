const { spawn, execSync } = require('child_process');
const path = require('path');
const fs = require('fs');
const http = require('http');

const rootDir = path.resolve(__dirname, '..');
const frontendDir = path.join(rootDir, 'frontend');
const backendDir = __dirname;
const cloudflaredPath = path.join(rootDir, 'tools', 'cloudflared.exe');

function checkPort3001() {
  return new Promise((resolve) => {
    const req = http.get('http://127.0.0.1:3001/api/health', (res) => {
      res.resume();
      resolve(res.statusCode === 200);
    });
    req.on('error', () => resolve(false));
    req.setTimeout(1500, () => {
      req.destroy();
      resolve(false);
    });
  });
}

async function main() {
  console.log('==============================================================');
  console.log('  Smart Building TC2-301 - Internet Public Link Launcher');
  console.log('==============================================================\n');

  // 1. Build frontend if dist/index.html is missing or update latest build
  console.log('[1/3] กำลัง Build หน้าเว็บ React ล่าสุด...');
  try {
    execSync('npm.cmd run build', { cwd: frontendDir, stdio: 'inherit' });
  } catch (err) {
    console.error('[ERROR] Build หน้าเว็บไม่สำเร็จ:', err.message);
    process.exit(1);
  }

  // 2. Start backend server (if not already running on 127.0.0.1:3001)
  console.log('\n[2/3] กำลังเปิดเซิร์ฟเวอร์หลักที่ http://127.0.0.1:3001 ...');
  let serverProc = null;
  const alreadyUp = await checkPort3001();
  if (alreadyUp) {
    console.log('  -> พบเซิร์ฟเวอร์พอร์ต 3001 เปิดทำงานอยู่แล้ว!');
  } else {
    serverProc = spawn(process.execPath, [path.join(backendDir, 'server.js')], {
      cwd: backendDir,
      stdio: 'inherit',
    });

    let ready = false;
    for (let i = 0; i < 20; i++) {
      await new Promise((r) => setTimeout(r, 500));
      if (await checkPort3001()) {
        ready = true;
        break;
      }
    }

    if (!ready) {
      console.error('[ERROR] เซิร์ฟเวอร์พอร์ต 3001 ไม่ตอบสนอง');
      if (serverProc) serverProc.kill();
      process.exit(1);
    }
    console.log('  -> เซิร์ฟเวอร์ http://127.0.0.1:3001 พร้อมใช้งานแล้ว!\n');
  }

  // 3. Verify cloudflared exists
  if (!fs.existsSync(cloudflaredPath)) {
    console.error('[ERROR] ไม่พบไฟล์ tools/cloudflared.exe');
    if (serverProc) serverProc.kill();
    process.exit(1);
  }

  // 4. Launch cloudflared tunnel directly in the same console window
  console.log('[3/3] กำลังเชื่อมต่อ Cloudflare Tunnel เพื่อสร้างลิงก์สาธารณะ...');
  console.log('==============================================================');
  console.log('  รอสักครู่ ลิงก์ https://....trycloudflare.com จะแสดงในกรอบด้านล่าง');
  console.log('  (เปิดหน้าต่างเดียวนี้ค้างไว้ตลอดเวลาที่ให้คนอื่นเข้าใช้งาน)');
  console.log('==============================================================\n');

  const tunnelProc = spawn(
    cloudflaredPath,
    ['tunnel', '--url', 'http://127.0.0.1:3001'],
    { cwd: rootDir, stdio: 'inherit' }
  );

  const cleanup = () => {
    try { tunnelProc.kill(); } catch {}
    if (serverProc) {
      try { serverProc.kill(); } catch {}
    }
    process.exit(0);
  };

  process.on('SIGINT', cleanup);
  process.on('SIGTERM', cleanup);
}

main();
