// SPDX-License-Identifier: GPL-3.0-or-later
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { test } = require('node:test');
const patch = require('../web/viewport-worker.cjs');

test('paper viewport reads LibreDWG VIEWTWIST and inverts the camera angle', () => {
  const source = readFileSync(join(__dirname,
    '../node_modules/@mlightcad/libredwg-converter/dist/libredwg-parser-worker.js'), 'utf8');
  const worker = patch(source);
  assert.doesNotMatch(worker, /"twist_angle"/);
  assert.match(worker, /-\([\w$]+\.dwg_dynapi_entity_data\([\w$]+,"VIEWTWIST"\) \?\? 0\)/);
  // The VPORT table is a separate reader. Do not edit it as a side effect.
  assert.match(worker, /"view_twist"/);
  assert.throws(() => patch(worker), /Review DWG VIEWPORT/);
});

test('reject unknown and ambiguous parser builds', () => {
  const call = "reader.dwg_dynapi_entity_data(entity, 'twist_angle')";
  assert.throws(() => patch(''), /Review DWG VIEWPORT/);
  assert.throws(() => patch(call + ',' + call), /Review DWG VIEWPORT/);
});
