import {readFile} from 'node:fs/promises';
import {fileURLToPath} from 'node:url';
import {expect, test} from '@playwright/test';

const example = fileURLToPath(new URL(
  '../../docs/examples/timeline/xaiver-scoped-cast-anchor-ptl.json', import.meta.url));
const sample = JSON.parse(await readFile(example, 'utf8'));
const fileInput = page => page.locator('#open');
const diagnostics = page => page.locator('#validation');
const save = page => page.getByRole('button', {name: '匯出 JSON'});
const anchor = page => page.locator('#anchors').getByRole('button', {name: /機制怪讀條/});

test('imports the NPC example, inserts a prompt template, and round-trips the download', async ({page}) => {
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.goto('/ptl.html');
  await fileInput(page).setInputFiles(example);
  await expect(page.locator('#notice')).toContainText('已讀取');
  await expect(diagnostics(page)).toContainText('校驗通過');
  await anchor(page).click();
  const actionId = page.locator('#anchor').getByLabel('技能 ID', {exact: false});
  await expect(actionId).toHaveValue('601');
  await expect(page.getByLabel(/NPC 名稱 ID/)).toHaveValue('12345');
  await actionId.fill('601|602');
  await expect(diagnostics(page)).toContainText('校驗通過');
  await page.getByLabel('行為組範本').selectOption('mitigation');
  await page.getByRole('button', {name:'插入提示範本'}).click();
  await expect(page.locator('#entries')).toContainText('減傷提示');

  const downloadEvent = page.waitForEvent('download');
  await save(page).click();
  const download = await downloadEvent;
  expect(await download.failure()).toBeNull();
  const exported = JSON.parse(await readFile(await download.path(), 'utf8'));
  expect(exported.Anchors[1].Sync).toMatchObject({ActionId:'601|602', NpcNameId:12345});
  expect(exported.Entries).toHaveLength(2);
  const added = exported.Entries[1];
  expect(added.Guid).not.toBe(sample.Entries[0].Guid);
  expect(added).toMatchObject({
    StartAnchorGuid: sample.Anchors[1].Guid,
    Offset: 0,
    EntryGroup: {Type:'serial', Children:[{Type:'action', Actions:[{Type:'showhint'}]}]}
  });

  await page.reload();
  await fileInput(page).setInputFiles({name:'roundtrip.ptl', mimeType:'application/json',
    buffer:Buffer.from(JSON.stringify(exported))});
  await expect(diagnostics(page)).toContainText('校驗通過');
  await anchor(page).click();
  await expect(actionId).toHaveValue('601|602');
  await expect(page.locator('#entries')).toContainText('減傷提示');
  expect(errors).toEqual([]);
});

test('locates an invalid offset, blocks export, and keeps the draft after a malformed import', async ({page}) => {
  await page.goto('/ptl.html');
  const invalid = structuredClone(sample);
  invalid.Entries[0].Offset = 20;
  await fileInput(page).setInputFiles({name:'offset.ptl', mimeType:'application/json',
    buffer:Buffer.from(JSON.stringify(invalid))});
  const issue = diagnostics(page);
  await expect(issue).toContainText('/Entries/0/Offset');
  await expect(save(page)).toBeDisabled();
  await issue.getByRole('button', {name:/同步後顯示提示/}).click();
  const offset = page.getByLabel('偏移（秒）');
  await expect(offset).toHaveValue('20');
  await fileInput(page).setInputFiles({name:'broken.ptl', mimeType:'application/json',
    buffer:Buffer.from('{')});
  await expect(page.locator('#notice')).toContainText('未匯入');
  await expect(offset).toHaveValue('20');
  await offset.fill('0.5');
  await expect(diagnostics(page)).toContainText('校驗通過');
  await expect(save(page)).toBeEnabled();
});

test('filters anchors by phase, keeping the original document intact on export', async ({page}) => {
  const doc=structuredClone(sample);
  doc.Anchors[1].IsPhaseAnchor=true;
  await page.goto('/ptl.html');
  await fileInput(page).setInputFiles({name:'phases.ptl',mimeType:'application/json',
    buffer:Buffer.from(JSON.stringify(doc))});
  const picker=page.getByLabel('階段篩選');
  const anchors=page.locator('#anchors');
  await expect(anchors.getByRole('button')).toHaveCount(doc.Anchors.length);
  await picker.selectOption('phase:1');
  await expect(anchor(page)).toBeVisible();
  await expect(anchors.getByRole('button')).toHaveCount(doc.Anchors.length-1);
  const downloadEvent=page.waitForEvent('download');
  await save(page).click();
  const download=await downloadEvent;
  const exported=JSON.parse(await readFile(await download.path(),'utf8'));
  expect(exported.Anchors).toEqual(doc.Anchors);
  expect(exported.Entries).toEqual(doc.Entries);
  await picker.selectOption('all');
  await expect(anchors.getByRole('button')).toHaveCount(doc.Anchors.length);
});
