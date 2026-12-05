import {expect,test} from '@playwright/test';

const event = page => page.locator('button.event');
const start = page => page.locator('#editStart');
test('plain arrows move a selected event in snapped mode',async({page})=>{
  await page.goto('/');
  await page.locator('#add').click();
  await page.locator('#timelineScroll').focus();
  await page.keyboard.press('ArrowRight');
  await expect(start(page)).toHaveValue('10.5');
  await page.keyboard.press('ArrowLeft');
  await expect(start(page)).toHaveValue('10');
});

test('snapping cannot move the event past the right boundary',async({page})=>{
  await page.goto('/');
  await page.locator('#importFile').setInputFiles({
    name:'right-edge.json',mimeType:'application/json',buffer:Buffer.from(JSON.stringify({
      schemaVersion:1,title:'Right edge',durationSeconds:2.9,events:[
        {id:'edge',name:'邊界',category:'boss',startSeconds:2.5,durationSeconds:.2}
      ]
    }))
  });
  await expect(page.locator('#status')).toContainText('已匯入');
  await event(page).click();
  await page.locator('#timelineScroll').focus();
  await page.keyboard.press('Shift+ArrowRight');
  await expect(start(page)).toHaveValue('2.7');
  await page.keyboard.press('Shift+ArrowRight');
  await expect(start(page)).toHaveValue('2.7');
});

test('selecting an event is not an undo step',async({page})=>{
  await page.goto('/');
  await page.locator('#add').click();
  await event(page).click();
  await page.locator('#undo').click();
  await expect(event(page)).toHaveCount(0);
  await page.locator('#redo').click();
  await expect(event(page)).toHaveCount(1);
});


test('oversized timeline imports do not replace the existing draft',async({page})=>{
  await page.goto('/');
  await page.locator('#add').click();
  const data={schemaVersion:1,title:'Larger than plugin file limit',durationSeconds:1,events:[
    {id:'tiny',name:'不應取代',category:'boss',startSeconds:0,durationSeconds:.5}
  ]};
  await page.locator('#importFile').setInputFiles({
    name:'large.json',mimeType:'application/json',
    buffer:Buffer.from(JSON.stringify(data)+' '.repeat(1_000_000))
  });
  await expect(page.locator('#status')).toContainText('不可超過 1 MB');
  await expect(event(page)).toContainText('新事件');
});
