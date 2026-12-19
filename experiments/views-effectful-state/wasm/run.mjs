import { chromium } from 'playwright';
const browser = await chromium.launch({headless:true});
try {
 const page = await browser.newPage();
 page.on('console', m => console.log(m.text()));
 page.on('pageerror', e => console.log('PAGE ERROR',e.message));
 await page.goto('http://127.0.0.1:8765/');
 await page.waitForSelector('body[data-done=true]',{timeout:60000});
 const result=await page.locator('#result').innerText();
 console.log(result);
 if(result.includes('BOOT ERROR') || !result.includes('IO: PASS') || !result.includes('Eff: PASS')) process.exitCode=1;
} finally { await browser.close(); }
