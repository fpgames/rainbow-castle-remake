'use strict';
/*
 * MMPX style-preserving 2x pixel art magnification.
 * Port of the reference implementation by Morgan McGuire & Mara Gagiu (2021),
 * available under the MIT license:
 * https://casual-effects.com/research/McGuire2021PixelArt/
 * JavaScript port for this plugin; the output palette equals the input palette.
 */
const { create } = require('./image');

function pack(d, i) {
  // Fully transparent pixels compare equal regardless of their RGB.
  if (d[i + 3] === 0) return 0;
  return ((d[i + 3] << 24) | (d[i + 2] << 16) | (d[i + 1] << 8) | d[i]) >>> 0;
}

function luma(c) {
  const a = c >>> 24;
  return (((c >>> 16) & 0xff) + ((c >>> 8) & 0xff) + (c & 0xff) + 1) * (256 - a);
}

const allEq2 = (B, A0, A1) => B === A0 && B === A1;
const allEq3 = (B, A0, A1, A2) => B === A0 && B === A1 && B === A2;
const allEq4 = (B, A0, A1, A2, A3) => B === A0 && B === A1 && B === A2 && B === A3;
const anyEq3 = (B, A0, A1, A2) => B === A0 || B === A1 || B === A2;
const noneEq2 = (B, A0, A1) => B !== A0 && B !== A1;
const noneEq4 = (B, A0, A1, A2, A3) => B !== A0 && B !== A1 && B !== A2 && B !== A3;

function mmpx2x(img) {
  const W = img.w, H = img.h;
  const packed = new Uint32Array(W * H);
  for (let i = 0; i < W * H; i++) packed[i] = pack(img.data, i * 4);
  const src = (x, y) => {
    if (x < 0) x = 0; else if (x >= W) x = W - 1;
    if (y < 0) y = 0; else if (y >= H) y = H - 1;
    return packed[y * W + x];
  };
  const out = new Uint32Array(W * 2 * H * 2);
  const OW = W * 2;

  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const A = src(x - 1, y - 1), B = src(x, y - 1), C = src(x + 1, y - 1);
      const D = src(x - 1, y), E = src(x, y), F = src(x + 1, y);
      const G = src(x - 1, y + 1), H_ = src(x, y + 1), I = src(x + 1, y + 1);
      const Q = src(x - 2, y), R = src(x + 2, y);
      let J = E, K = E, L = E, M = E;

      if (A !== E || B !== E || C !== E || D !== E || F !== E || G !== E || H_ !== E || I !== E) {
        const P = src(x, y - 2), S = src(x, y + 2);
        const Bl = luma(B), Dl = luma(D), El = luma(E), Fl = luma(F), Hl = luma(H_);

        // 1:1 slope rules
        if ((D === B && D !== H_ && D !== F) && (El >= Dl || E === A) && anyEq3(E, A, C, G) && ((El < Dl) || A !== D || E !== P || E !== Q)) J = D;
        if ((B === F && B !== D && B !== H_) && (El >= Bl || E === C) && anyEq3(E, A, C, I) && ((El < Bl) || C !== B || E !== P || E !== R)) K = B;
        if ((H_ === D && H_ !== F && H_ !== B) && (El >= Hl || E === G) && anyEq3(E, A, G, I) && ((El < Hl) || G !== H_ || E !== S || E !== Q)) L = H_;
        if ((F === H_ && F !== B && F !== D) && (El >= Fl || E === I) && anyEq3(E, C, G, I) && ((El < Fl) || I !== H_ || E !== R || E !== S)) M = F;

        // Intersection rules
        if ((E !== F && allEq4(E, C, I, D, Q) && allEq2(F, B, H_)) && (F !== src(x + 3, y))) { K = F; M = F; }
        if ((E !== D && allEq4(E, A, G, F, R) && allEq2(D, B, H_)) && (D !== src(x - 3, y))) { J = D; L = D; }
        if ((E !== H_ && allEq4(E, G, I, B, P) && allEq2(H_, D, F)) && (H_ !== src(x, y + 3))) { L = H_; M = H_; }
        if ((E !== B && allEq4(E, A, C, H_, S) && allEq2(B, D, F)) && (B !== src(x, y - 3))) { J = B; K = B; }
        if (Bl < El && allEq4(E, G, H_, I, S) && noneEq4(E, A, D, C, F)) { J = B; K = B; }
        if (Hl < El && allEq4(E, A, B, C, P) && noneEq4(E, D, G, I, F)) { L = H_; M = H_; }
        if (Fl < El && allEq4(E, A, D, G, Q) && noneEq4(E, B, C, I, H_)) { K = F; M = F; }
        if (Dl < El && allEq4(E, C, F, I, R) && noneEq4(E, B, A, G, H_)) { J = D; L = D; }

        // 2:1 slope rules
        if (H_ !== B) {
          if (H_ !== A && H_ !== E && H_ !== C) {
            if (allEq3(H_, G, F, R) && noneEq2(H_, D, src(x + 2, y - 1))) L = M;
            if (allEq3(H_, I, D, Q) && noneEq2(H_, F, src(x - 2, y - 1))) M = L;
          }
          if (B !== I && B !== G && B !== E) {
            if (allEq3(B, A, F, R) && noneEq2(B, D, src(x + 2, y + 1))) J = K;
            if (allEq3(B, C, D, Q) && noneEq2(B, F, src(x - 2, y + 1))) K = J;
          }
        }
        if (F !== D) {
          if (D !== I && D !== E && D !== C) {
            if (allEq3(D, A, H_, S) && noneEq2(D, B, src(x + 1, y + 2))) J = L;
            if (allEq3(D, G, B, P) && noneEq2(D, H_, src(x + 1, y - 2))) L = J;
          }
          if (F !== E && F !== A && F !== G) {
            if (allEq3(F, C, H_, S) && noneEq2(F, B, src(x - 1, y + 2))) K = M;
            if (allEq3(F, I, B, P) && noneEq2(F, H_, src(x - 1, y - 2))) M = K;
          }
        }
      }

      const o = (y * 2) * OW + x * 2;
      out[o] = J; out[o + 1] = K; out[o + OW] = L; out[o + OW + 1] = M;
    }
  }

  const res = create(W * 2, H * 2);
  for (let i = 0; i < out.length; i++) {
    const c = out[i], d = i * 4;
    res.data[d] = c & 0xff; res.data[d + 1] = (c >>> 8) & 0xff;
    res.data[d + 2] = (c >>> 16) & 0xff; res.data[d + 3] = c >>> 24;
  }
  return res;
}

// Integer scales: 2 -> one MMPX pass, 4 -> two passes, other k -> nearest neighbour fallback.
function upscale(img, k) {
  if (k === 1) return img;
  if (k === 2) return mmpx2x(img);
  if (k === 4) return mmpx2x(mmpx2x(img));
  const { scaleNearest } = require('./image');
  return scaleNearest(img, k);
}

module.exports = { mmpx2x, upscale };
