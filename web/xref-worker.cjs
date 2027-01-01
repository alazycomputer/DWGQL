// SPDX-License-Identifier: GPL-3.0-or-later
'use strict';

// LibreDWG has BLOCK_HEADER group 1, but libredwg-web 0.9.16 drops it
// while exporting block records. Read it before the WASM object is freed.
module.exports = function patchXrefWorker(source) {
  const lookup = /([\w$]+)\.dwg_dynapi_entity_data\(([\w$]+),\s*["']block_scaling["']\)[\s\S]{0,2200}?return\s*\{\s*\.\.\.[\w$]+,\s*flags:\s*([\w$]+),\s*description:/g;
  if (source.match(lookup)?.length !== 1) {
    throw new Error('Review DWG Xref path handling after parser changes.');
  }
  return source.replace(lookup, (match, reader, record, flags) =>
    match.replace(/description:$/, 'xrefPath:(' + flags + '&12)?' +
      reader + '.dwg_dynapi_entity_data(' + record + ',"xref_pname"):"",description:'));
};
