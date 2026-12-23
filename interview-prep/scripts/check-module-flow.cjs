// Optional regression: Node + Playwright; uses only isolated, synthetic browser data.
const assert = require('node:assert/strict');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require('playwright');
const url = pathToFileURL(path.resolve(__dirname, '../learning-os.html')).href;
const key = 'interview-learning-os-v3';
const answer = 'Synthetic test response with sufficient length.';
async function run(browser, width, height) {
  const page = await browser.newPage({ viewport: { width, height }, reducedMotion: 'reduce' });
  const problems = [];
  page.setDefaultTimeout(4000);
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (['warning', 'error'].includes(m.type())) problems.push(m.text()); });
  let accept = true;
  page.on('dialog', d => accept ? d.accept() : d.dismiss());
  const state = () => page.evaluate(k => JSON.parse(localStorage.getItem(k)), key);
  const click = id => page.click('#' + id);
  const screenshot = name => process.env.QA_DIR && page.screenshot({
    path: path.join(process.env.QA_DIR, name + '-' + width + '.png')
  });
  const cards = page.locator('#knowledge-results [data-section-id]');
  const practice = page.locator('#knowledge-reader-content button');
  const notes = page.locator('.module-notes');
  async function bounds(id) {
    const overflow = await page.locator(id).evaluate(el => [
      el.scrollHeight - el.clientHeight, el.scrollWidth - el.clientWidth,
      document.documentElement.scrollWidth - innerWidth
    ]);
    assert.ok(overflow.every(n => n <= 1), id + ' overflow ' + overflow);
  }
  async function step() {
    await bounds('#session-dialog');
    await click('next-phase');
  }
  await page.goto(url);
  assert.equal(page.url(), url);
  assert.match(await page.title(), /Learning OS/);
  assert.ok((await page.innerText('main')).length > 100);
  assert.equal(await page.locator('vite-error-overlay, nextjs-portal').count(), 0);
  await screenshot('entry');
  await page.click('[data-knowledge-cluster="K5"]');
  await page.fill('#knowledge-search', 'not-a-module');
  await click('interview-modules');
  assert.equal(await cards.count(), 10);
  assert.equal(await page.inputValue('#knowledge-search'), '');
  const lessons = await page.evaluate(() => window.INTERVIEW_KNOWLEDGE.sections.filter(s => s.reviewPrompt));
  assert.equal(lessons.length, 8);
  for (const [i, lesson] of lessons.entries()) {
    const card = cards.nth(i + 1);
    assert.equal(await card.getAttribute('data-section-id'), lesson.id);
    await card.click();
    assert.equal(await notes.evaluate(el => el.open), false);
    assert.doesNotMatch(await page.innerText('#knowledge-reader-content'), /拆解与示例/);
    if (i === 6) await screenshot('closed');
    await notes.locator('summary').click();
    assert.match(await notes.innerText(), /错因回补/);
    if (i === 6) await screenshot('open');
    await bounds('#knowledge-dialog');
    await practice.click();
    assert.equal((await state()).draft.taskId, lesson.practiceId);
    await click('close-session');
  }
  await cards.nth(9).click();
  accept = false;
  await practice.click();
  assert.ok(await page.isVisible('#knowledge-dialog'));
  assert.equal((await state()).draft.taskId, lessons[7].practiceId);
  accept = true;
  await practice.click();
  assert.equal((await state()).draft.taskId, 'k8-fde-live-case');
  await click('close-session');
  assert.equal((await state()).evidence.length, 0);
  await page.evaluate(({key, lessons}) => {
    const s = JSON.parse(localStorage.getItem(key));
    s.draft = null;
    for (const lesson of lessons) s.nodes[lesson.practiceId] = {
      attempts: 1, reviews: 0, nextDue: new Date(Date.now() - 60000).toISOString()
    };
    localStorage.setItem(key, JSON.stringify(s));
  }, {key, lessons});
  await page.reload();
  await click('interview-modules');
  for (const [i, lesson] of lessons.entries()) {
    await cards.nth(i + 1).click();
    assert.match(await practice.innerText(), /开始复测/);
    await practice.click();
    assert.equal(await page.innerText('#session-mode'), 'DELAYED REVIEW');
    assert.equal(await page.textContent('#transfer-prompt'), lesson.reviewPrompt);
    if (i !== 6) {
      await click('close-session');
      continue;
    }
    await step();
    await page.fill('#retrieve-response', answer);
    await step();
    await page.fill('#construct-response', answer);
    await step();
    assert.ok(!await page.isVisible('#rubric-list'));
    await screenshot('challenge');
    await page.fill('#transfer-response', answer);
    await step();
    assert.ok((await page.innerText('#rubric-list')).includes(lesson.reviewCheck));
    await screenshot('feedback');
    await page.selectOption('#ai-usage', 'none');
    for (const select of await page.locator('[data-score]').all()) await select.selectOption('3');
    await page.fill('#feedback-notes', answer);
    await step();
    await page.fill('#exit-response', answer);
    await step();
    const s = await state();
    assert.equal(s.evidence.length, 1);
    assert.equal(s.evidence[0].unaidedTransfer, true);
    assert.ok(Date.parse(s.nodes[lesson.practiceId].nextDue) > Date.now());
    await cards.nth(i + 1).click();
    assert.match(await page.innerText('.module-status'), /距复测/);
    await click('close-knowledge-reader');
  }
  assert.deepEqual(problems, []);
  await page.close();
  console.log(width, 'passed: cold start, 9 links, cancellation, 8 variants, scoring and scheduling');
}
(async () => {
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || undefined });
  try {
    await run(browser, 1440, 960);
    await run(browser, 390, 844);
  } finally { await browser.close(); }
})().catch(e => { console.error(e); process.exitCode = 1; });
