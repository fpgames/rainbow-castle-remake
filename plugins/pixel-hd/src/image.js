'use strict';
// Minimal RGBA image helpers. Image = { w, h, data: Uint8Array(w*h*4) }.
const fs = require('node:fs');
const path = require('node:path');
const { PNG } = require('pngjs');
const jpeg = require('jpeg-js');

function create(w, h) {
  return { w, h, data: new Uint8Array(w * h * 4) };
}

function clone(img) {
  return { w: img.w, h: img.h, data: new Uint8Array(img.data) };
}

function readImage(file) {
  const buf = fs.readFileSync(file);
  if (buf.length > 8 && buf[0] === 0x89 && buf[1] === 0x50 && buf[2] === 0x4e && buf[3] === 0x47) {
    const png = PNG.sync.read(buf);
    return { w: png.width, h: png.height, data: new Uint8Array(png.data) };
  }
  if (buf.length > 3 && buf[0] === 0xff && buf[1] === 0xd8) {
    const j = jpeg.decode(buf, { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 });
    return { w: j.width, h: j.height, data: new Uint8Array(j.data) };
  }
  throw new Error(`不支持的图片格式（只支持 PNG / JPEG）：${file}`);
}

function writePng(file, img) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const png = new PNG({ width: img.w, height: img.h });
  png.data = Buffer.from(img.data.buffer, img.data.byteOffset, img.data.byteLength);
  fs.writeFileSync(file, PNG.sync.write(png, { colorType: 6 }));
}

function idx(img, x, y) {
  return (y * img.w + x) * 4;
}

function crop(img, x, y, w, h) {
  const out = create(w, h);
  for (let yy = 0; yy < h; yy++) {
    for (let xx = 0; xx < w; xx++) {
      const sx = x + xx, sy = y + yy;
      if (sx < 0 || sy < 0 || sx >= img.w || sy >= img.h) continue;
      const s = idx(img, sx, sy), d = idx(out, xx, yy);
      out.data[d] = img.data[s]; out.data[d + 1] = img.data[s + 1];
      out.data[d + 2] = img.data[s + 2]; out.data[d + 3] = img.data[s + 3];
    }
  }
  return out;
}

// Copy src into dst at (dx, dy). Transparent source pixels are skipped when `over` is true.
function blit(dst, src, dx, dy, over = false) {
  for (let y = 0; y < src.h; y++) {
    for (let x = 0; x < src.w; x++) {
      const tx = dx + x, ty = dy + y;
      if (tx < 0 || ty < 0 || tx >= dst.w || ty >= dst.h) continue;
      const s = idx(src, x, y);
      if (over && src.data[s + 3] === 0) continue;
      const d = idx(dst, tx, ty);
      dst.data[d] = src.data[s]; dst.data[d + 1] = src.data[s + 1];
      dst.data[d + 2] = src.data[s + 2]; dst.data[d + 3] = src.data[s + 3];
    }
  }
}

function scaleNearest(img, k) {
  const out = create(img.w * k, img.h * k);
  for (let y = 0; y < out.h; y++) {
    const sy = Math.floor(y / k);
    for (let x = 0; x < out.w; x++) {
      const s = idx(img, Math.floor(x / k), sy), d = idx(out, x, y);
      out.data[d] = img.data[s]; out.data[d + 1] = img.data[s + 1];
      out.data[d + 2] = img.data[s + 2]; out.data[d + 3] = img.data[s + 3];
    }
  }
  return out;
}

// Pixel art uses binary alpha: alpha < 128 becomes fully transparent black, otherwise opaque.
function binarizeAlpha(img) {
  const d = img.data;
  for (let i = 0; i < d.length; i += 4) {
    if (d[i + 3] < 128) { d[i] = 0; d[i + 1] = 0; d[i + 2] = 0; d[i + 3] = 0; } else d[i + 3] = 255;
  }
  return img;
}

function bbox(img) {
  let x0 = img.w, y0 = img.h, x1 = -1, y1 = -1;
  for (let y = 0; y < img.h; y++) {
    for (let x = 0; x < img.w; x++) {
      if (img.data[idx(img, x, y) + 3] > 0) {
        if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y;
      }
    }
  }
  if (x1 < 0) return null;
  return { x: x0, y: y0, w: x1 - x0 + 1, h: y1 - y0 + 1 };
}

function fill(img, rgba) {
  for (let i = 0; i < img.data.length; i += 4) {
    img.data[i] = rgba[0]; img.data[i + 1] = rgba[1]; img.data[i + 2] = rgba[2]; img.data[i + 3] = rgba[3];
  }
  return img;
}

// Composite src over an opaque background color (used for AI reference images).
function flatten(img, rgb) {
  const out = create(img.w, img.h);
  for (let i = 0; i < img.data.length; i += 4) {
    const a = img.data[i + 3] / 255;
    out.data[i] = Math.round(img.data[i] * a + rgb[0] * (1 - a));
    out.data[i + 1] = Math.round(img.data[i + 1] * a + rgb[1] * (1 - a));
    out.data[i + 2] = Math.round(img.data[i + 2] * a + rgb[2] * (1 - a));
    out.data[i + 3] = 255;
  }
  return out;
}

module.exports = { create, clone, readImage, writePng, idx, crop, blit, scaleNearest, binarizeAlpha, bbox, fill, flatten };
