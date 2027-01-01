// SPDX-License-Identifier: GPL-3.0-or-later
'use strict';

// @mlightcad/libredwg-converter 3.16.31 bundles its own entity reader.
// Its VIEWPORT lookup uses "twist_angle", which the bundled WASM does not
// expose for this entity. VIEWTWIST (group 51) is the rotation of the view.
// AcGiViewport.dcsCenterToWcs and the renderer rotate the camera instead,
// so the correction must invert the angle as well as read the right field.
module.exports = function patchViewportWorker(source) {
  const lookup = /([\w$]+\.dwg_dynapi_entity_data\([\w$]+,\s*)["']twist_angle["']\)/g;
  const matches = source.match(lookup);
  if (matches?.length !== 1) {
    throw new Error('Review DWG VIEWPORT twist handling after parser changes.');
  }
  return source.replace(lookup, '-($1"VIEWTWIST") ?? 0)');
};
