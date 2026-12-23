const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const root = path.join(__dirname, '..');
const read = file => fs.readFileSync(path.join(root, file), 'utf8').replace(/\r\n/g, '\n');
const index = JSON.parse(read('knowledge-index.js').split('window.INTERVIEW_KNOWLEDGE = ')[1].trim().slice(0, -1));
const modules = index.sections.filter(s => s.documentId === 'interview-modules');
const questions = index.sections.filter(s => s.documentId === 'question-bank');
const tasks = new Set([...read('learning-os.js').matchAll(/id: '([^']+)', cluster:/g)].map(m => m[1]));
const core = new Set([...read('question-bank.md').matchAll(/^- \*\*([A-Z]\d+) · P/gm)].map(m => m[1]));
const fde = new Set([...read('fde-2026-job-search-guide.md').matchAll(/^\d+\. \*\*(FDE-Q\d+)\*\*/gm)].map(m => m[1]));
assert.equal(modules.length, 10);
const guide = read('interview-modules.md');
const lessons = modules.slice(1, 9);
assert.equal(new Set(lessons.map(s => s.practiceId)).size, 8);
assert.equal(new Set(lessons.map(s => s.reviewPrompt)).size, 8);
assert.equal(core.size, 90);
assert.equal(fde.size, 230);
for (const [letter, cluster] of Object.entries({V:'K5', E:'K6', C:'K7'})) {
  assert.deepEqual(questions.find(s => s.title.startsWith(letter + '.')).clusters, [cluster]);
}
for (const [i, section] of modules.entries()) {
  assert.ok(section.snippet && !section.snippet.includes('|'), section.title);
  if (i) {
    assert.ok(section.title.startsWith('0' + i + ' ·'), section.title);
    assert.ok(tasks.has(section.practiceId), section.title);
  }
  if (i > 0 && i < 9) {
    let last = -1;
    for (const label of ['主问','闭卷起步','拆解与示例','追问','交付与自测','错因回补','资料与题号']) {
      const pos = section.content.indexOf('**' + label + '**');
      assert.ok(pos > last, section.title + label);
      last = pos;
    }
    for (const text of [section.reviewPrompt, section.reviewCheck]) {
      assert.ok(text && text.length > 15 && guide.includes(text), section.title);
      assert.ok(!section.content.includes(text) && !section.snippet.includes(text), 'early review disclosure');
    }
    assert.ok(guide.includes(section.content), 'rebuild the knowledge index');
  }
  for (const [id] of section.content.matchAll(/\b(?:FDE-Q\d+|[RMVESGCB]\d+)\b/g)) {
    assert.ok(core.has(id) || fde.has(id), id);
  }
  for (const [,href] of section.content.matchAll(/\]\(([^)]+)\)/g)) {
    if (!href.startsWith('https://')) assert.ok(fs.existsSync(path.join(root, href.split('#')[0])), href);
  }
}
for (const name of ['README.md', 'learning-experience-v3.md']) {
  assert.ok(read(name).includes(index.documents.length + ' 份 Markdown'), name);
  assert.ok(read(name).includes(index.sections.length + ' 个章节') || read(name).includes(index.sections.length + ' 个标题章节'), name);
  assert.ok(read(name).includes(tasks.size + ' 个'), name);
}
console.log('Verified 8 modules, rehearsal plan, local references, practice targets, question groups and catalog counts.');
