"use strict";
var __getOwnPropNames = Object.getOwnPropertyNames;
var __commonJS = (cb, mod) => function __require() {
  try {
    return mod || (0, cb[__getOwnPropNames(cb)[0]])((mod = { exports: {} }).exports, mod), mod.exports;
  } catch (e) {
    throw mod = 0, e;
  }
};

// node_modules/pngjs/lib/chunkstream.js
var require_chunkstream = __commonJS({
  "node_modules/pngjs/lib/chunkstream.js"(exports2, module2) {
    "use strict";
    var util = require("util");
    var Stream = require("stream");
    var ChunkStream = module2.exports = function() {
      Stream.call(this);
      this._buffers = [];
      this._buffered = 0;
      this._reads = [];
      this._paused = false;
      this._encoding = "utf8";
      this.writable = true;
    };
    util.inherits(ChunkStream, Stream);
    ChunkStream.prototype.read = function(length, callback) {
      this._reads.push({
        length: Math.abs(length),
        // if length < 0 then at most this length
        allowLess: length < 0,
        func: callback
      });
      process.nextTick(
        function() {
          this._process();
          if (this._paused && this._reads && this._reads.length > 0) {
            this._paused = false;
            this.emit("drain");
          }
        }.bind(this)
      );
    };
    ChunkStream.prototype.write = function(data, encoding) {
      if (!this.writable) {
        this.emit("error", new Error("Stream not writable"));
        return false;
      }
      let dataBuffer;
      if (Buffer.isBuffer(data)) {
        dataBuffer = data;
      } else {
        dataBuffer = Buffer.from(data, encoding || this._encoding);
      }
      this._buffers.push(dataBuffer);
      this._buffered += dataBuffer.length;
      this._process();
      if (this._reads && this._reads.length === 0) {
        this._paused = true;
      }
      return this.writable && !this._paused;
    };
    ChunkStream.prototype.end = function(data, encoding) {
      if (data) {
        this.write(data, encoding);
      }
      this.writable = false;
      if (!this._buffers) {
        return;
      }
      if (this._buffers.length === 0) {
        this._end();
      } else {
        this._buffers.push(null);
        this._process();
      }
    };
    ChunkStream.prototype.destroySoon = ChunkStream.prototype.end;
    ChunkStream.prototype._end = function() {
      if (this._reads.length > 0) {
        this.emit("error", new Error("Unexpected end of input"));
      }
      this.destroy();
    };
    ChunkStream.prototype.destroy = function() {
      if (!this._buffers) {
        return;
      }
      this.writable = false;
      this._reads = null;
      this._buffers = null;
      this.emit("close");
    };
    ChunkStream.prototype._processReadAllowingLess = function(read) {
      this._reads.shift();
      let smallerBuf = this._buffers[0];
      if (smallerBuf.length > read.length) {
        this._buffered -= read.length;
        this._buffers[0] = smallerBuf.slice(read.length);
        read.func.call(this, smallerBuf.slice(0, read.length));
      } else {
        this._buffered -= smallerBuf.length;
        this._buffers.shift();
        read.func.call(this, smallerBuf);
      }
    };
    ChunkStream.prototype._processRead = function(read) {
      this._reads.shift();
      let pos = 0;
      let count = 0;
      let data = Buffer.alloc(read.length);
      while (pos < read.length) {
        let buf = this._buffers[count++];
        let len = Math.min(buf.length, read.length - pos);
        buf.copy(data, pos, 0, len);
        pos += len;
        if (len !== buf.length) {
          this._buffers[--count] = buf.slice(len);
        }
      }
      if (count > 0) {
        this._buffers.splice(0, count);
      }
      this._buffered -= read.length;
      read.func.call(this, data);
    };
    ChunkStream.prototype._process = function() {
      try {
        while (this._buffered > 0 && this._reads && this._reads.length > 0) {
          let read = this._reads[0];
          if (read.allowLess) {
            this._processReadAllowingLess(read);
          } else if (this._buffered >= read.length) {
            this._processRead(read);
          } else {
            break;
          }
        }
        if (this._buffers && !this.writable) {
          this._end();
        }
      } catch (ex) {
        this.emit("error", ex);
      }
    };
  }
});

// node_modules/pngjs/lib/interlace.js
var require_interlace = __commonJS({
  "node_modules/pngjs/lib/interlace.js"(exports2) {
    "use strict";
    var imagePasses = [
      {
        // pass 1 - 1px
        x: [0],
        y: [0]
      },
      {
        // pass 2 - 1px
        x: [4],
        y: [0]
      },
      {
        // pass 3 - 2px
        x: [0, 4],
        y: [4]
      },
      {
        // pass 4 - 4px
        x: [2, 6],
        y: [0, 4]
      },
      {
        // pass 5 - 8px
        x: [0, 2, 4, 6],
        y: [2, 6]
      },
      {
        // pass 6 - 16px
        x: [1, 3, 5, 7],
        y: [0, 2, 4, 6]
      },
      {
        // pass 7 - 32px
        x: [0, 1, 2, 3, 4, 5, 6, 7],
        y: [1, 3, 5, 7]
      }
    ];
    exports2.getImagePasses = function(width, height) {
      let images = [];
      let xLeftOver = width % 8;
      let yLeftOver = height % 8;
      let xRepeats = (width - xLeftOver) / 8;
      let yRepeats = (height - yLeftOver) / 8;
      for (let i = 0; i < imagePasses.length; i++) {
        let pass = imagePasses[i];
        let passWidth = xRepeats * pass.x.length;
        let passHeight = yRepeats * pass.y.length;
        for (let j = 0; j < pass.x.length; j++) {
          if (pass.x[j] < xLeftOver) {
            passWidth++;
          } else {
            break;
          }
        }
        for (let j = 0; j < pass.y.length; j++) {
          if (pass.y[j] < yLeftOver) {
            passHeight++;
          } else {
            break;
          }
        }
        if (passWidth > 0 && passHeight > 0) {
          images.push({ width: passWidth, height: passHeight, index: i });
        }
      }
      return images;
    };
    exports2.getInterlaceIterator = function(width) {
      return function(x, y, pass) {
        let outerXLeftOver = x % imagePasses[pass].x.length;
        let outerX = (x - outerXLeftOver) / imagePasses[pass].x.length * 8 + imagePasses[pass].x[outerXLeftOver];
        let outerYLeftOver = y % imagePasses[pass].y.length;
        let outerY = (y - outerYLeftOver) / imagePasses[pass].y.length * 8 + imagePasses[pass].y[outerYLeftOver];
        return outerX * 4 + outerY * width * 4;
      };
    };
  }
});

// node_modules/pngjs/lib/paeth-predictor.js
var require_paeth_predictor = __commonJS({
  "node_modules/pngjs/lib/paeth-predictor.js"(exports2, module2) {
    "use strict";
    module2.exports = function paethPredictor(left, above, upLeft) {
      let paeth = left + above - upLeft;
      let pLeft = Math.abs(paeth - left);
      let pAbove = Math.abs(paeth - above);
      let pUpLeft = Math.abs(paeth - upLeft);
      if (pLeft <= pAbove && pLeft <= pUpLeft) {
        return left;
      }
      if (pAbove <= pUpLeft) {
        return above;
      }
      return upLeft;
    };
  }
});

// node_modules/pngjs/lib/filter-parse.js
var require_filter_parse = __commonJS({
  "node_modules/pngjs/lib/filter-parse.js"(exports2, module2) {
    "use strict";
    var interlaceUtils = require_interlace();
    var paethPredictor = require_paeth_predictor();
    function getByteWidth(width, bpp, depth) {
      let byteWidth = width * bpp;
      if (depth !== 8) {
        byteWidth = Math.ceil(byteWidth / (8 / depth));
      }
      return byteWidth;
    }
    var Filter = module2.exports = function(bitmapInfo, dependencies) {
      let width = bitmapInfo.width;
      let height = bitmapInfo.height;
      let interlace = bitmapInfo.interlace;
      let bpp = bitmapInfo.bpp;
      let depth = bitmapInfo.depth;
      this.read = dependencies.read;
      this.write = dependencies.write;
      this.complete = dependencies.complete;
      this._imageIndex = 0;
      this._images = [];
      if (interlace) {
        let passes = interlaceUtils.getImagePasses(width, height);
        for (let i = 0; i < passes.length; i++) {
          this._images.push({
            byteWidth: getByteWidth(passes[i].width, bpp, depth),
            height: passes[i].height,
            lineIndex: 0
          });
        }
      } else {
        this._images.push({
          byteWidth: getByteWidth(width, bpp, depth),
          height,
          lineIndex: 0
        });
      }
      if (depth === 8) {
        this._xComparison = bpp;
      } else if (depth === 16) {
        this._xComparison = bpp * 2;
      } else {
        this._xComparison = 1;
      }
    };
    Filter.prototype.start = function() {
      this.read(
        this._images[this._imageIndex].byteWidth + 1,
        this._reverseFilterLine.bind(this)
      );
    };
    Filter.prototype._unFilterType1 = function(rawData, unfilteredLine, byteWidth) {
      let xComparison = this._xComparison;
      let xBiggerThan = xComparison - 1;
      for (let x = 0; x < byteWidth; x++) {
        let rawByte = rawData[1 + x];
        let f1Left = x > xBiggerThan ? unfilteredLine[x - xComparison] : 0;
        unfilteredLine[x] = rawByte + f1Left;
      }
    };
    Filter.prototype._unFilterType2 = function(rawData, unfilteredLine, byteWidth) {
      let lastLine = this._lastLine;
      for (let x = 0; x < byteWidth; x++) {
        let rawByte = rawData[1 + x];
        let f2Up = lastLine ? lastLine[x] : 0;
        unfilteredLine[x] = rawByte + f2Up;
      }
    };
    Filter.prototype._unFilterType3 = function(rawData, unfilteredLine, byteWidth) {
      let xComparison = this._xComparison;
      let xBiggerThan = xComparison - 1;
      let lastLine = this._lastLine;
      for (let x = 0; x < byteWidth; x++) {
        let rawByte = rawData[1 + x];
        let f3Up = lastLine ? lastLine[x] : 0;
        let f3Left = x > xBiggerThan ? unfilteredLine[x - xComparison] : 0;
        let f3Add = Math.floor((f3Left + f3Up) / 2);
        unfilteredLine[x] = rawByte + f3Add;
      }
    };
    Filter.prototype._unFilterType4 = function(rawData, unfilteredLine, byteWidth) {
      let xComparison = this._xComparison;
      let xBiggerThan = xComparison - 1;
      let lastLine = this._lastLine;
      for (let x = 0; x < byteWidth; x++) {
        let rawByte = rawData[1 + x];
        let f4Up = lastLine ? lastLine[x] : 0;
        let f4Left = x > xBiggerThan ? unfilteredLine[x - xComparison] : 0;
        let f4UpLeft = x > xBiggerThan && lastLine ? lastLine[x - xComparison] : 0;
        let f4Add = paethPredictor(f4Left, f4Up, f4UpLeft);
        unfilteredLine[x] = rawByte + f4Add;
      }
    };
    Filter.prototype._reverseFilterLine = function(rawData) {
      let filter = rawData[0];
      let unfilteredLine;
      let currentImage = this._images[this._imageIndex];
      let byteWidth = currentImage.byteWidth;
      if (filter === 0) {
        unfilteredLine = rawData.slice(1, byteWidth + 1);
      } else {
        unfilteredLine = Buffer.alloc(byteWidth);
        switch (filter) {
          case 1:
            this._unFilterType1(rawData, unfilteredLine, byteWidth);
            break;
          case 2:
            this._unFilterType2(rawData, unfilteredLine, byteWidth);
            break;
          case 3:
            this._unFilterType3(rawData, unfilteredLine, byteWidth);
            break;
          case 4:
            this._unFilterType4(rawData, unfilteredLine, byteWidth);
            break;
          default:
            throw new Error("Unrecognised filter type - " + filter);
        }
      }
      this.write(unfilteredLine);
      currentImage.lineIndex++;
      if (currentImage.lineIndex >= currentImage.height) {
        this._lastLine = null;
        this._imageIndex++;
        currentImage = this._images[this._imageIndex];
      } else {
        this._lastLine = unfilteredLine;
      }
      if (currentImage) {
        this.read(currentImage.byteWidth + 1, this._reverseFilterLine.bind(this));
      } else {
        this._lastLine = null;
        this.complete();
      }
    };
  }
});

// node_modules/pngjs/lib/filter-parse-async.js
var require_filter_parse_async = __commonJS({
  "node_modules/pngjs/lib/filter-parse-async.js"(exports2, module2) {
    "use strict";
    var util = require("util");
    var ChunkStream = require_chunkstream();
    var Filter = require_filter_parse();
    var FilterAsync = module2.exports = function(bitmapInfo) {
      ChunkStream.call(this);
      let buffers = [];
      let that = this;
      this._filter = new Filter(bitmapInfo, {
        read: this.read.bind(this),
        write: function(buffer) {
          buffers.push(buffer);
        },
        complete: function() {
          that.emit("complete", Buffer.concat(buffers));
        }
      });
      this._filter.start();
    };
    util.inherits(FilterAsync, ChunkStream);
  }
});

// node_modules/pngjs/lib/constants.js
var require_constants = __commonJS({
  "node_modules/pngjs/lib/constants.js"(exports2, module2) {
    "use strict";
    module2.exports = {
      PNG_SIGNATURE: [137, 80, 78, 71, 13, 10, 26, 10],
      TYPE_IHDR: 1229472850,
      TYPE_IEND: 1229278788,
      TYPE_IDAT: 1229209940,
      TYPE_PLTE: 1347179589,
      TYPE_tRNS: 1951551059,
      // eslint-disable-line camelcase
      TYPE_gAMA: 1732332865,
      // eslint-disable-line camelcase
      // color-type bits
      COLORTYPE_GRAYSCALE: 0,
      COLORTYPE_PALETTE: 1,
      COLORTYPE_COLOR: 2,
      COLORTYPE_ALPHA: 4,
      // e.g. grayscale and alpha
      // color-type combinations
      COLORTYPE_PALETTE_COLOR: 3,
      COLORTYPE_COLOR_ALPHA: 6,
      COLORTYPE_TO_BPP_MAP: {
        0: 1,
        2: 3,
        3: 1,
        4: 2,
        6: 4
      },
      GAMMA_DIVISION: 1e5
    };
  }
});

// node_modules/pngjs/lib/crc.js
var require_crc = __commonJS({
  "node_modules/pngjs/lib/crc.js"(exports2, module2) {
    "use strict";
    var crcTable = [];
    (function() {
      for (let i = 0; i < 256; i++) {
        let currentCrc = i;
        for (let j = 0; j < 8; j++) {
          if (currentCrc & 1) {
            currentCrc = 3988292384 ^ currentCrc >>> 1;
          } else {
            currentCrc = currentCrc >>> 1;
          }
        }
        crcTable[i] = currentCrc;
      }
    })();
    var CrcCalculator = module2.exports = function() {
      this._crc = -1;
    };
    CrcCalculator.prototype.write = function(data) {
      for (let i = 0; i < data.length; i++) {
        this._crc = crcTable[(this._crc ^ data[i]) & 255] ^ this._crc >>> 8;
      }
      return true;
    };
    CrcCalculator.prototype.crc32 = function() {
      return this._crc ^ -1;
    };
    CrcCalculator.crc32 = function(buf) {
      let crc = -1;
      for (let i = 0; i < buf.length; i++) {
        crc = crcTable[(crc ^ buf[i]) & 255] ^ crc >>> 8;
      }
      return crc ^ -1;
    };
  }
});

// node_modules/pngjs/lib/parser.js
var require_parser = __commonJS({
  "node_modules/pngjs/lib/parser.js"(exports2, module2) {
    "use strict";
    var constants = require_constants();
    var CrcCalculator = require_crc();
    var Parser = module2.exports = function(options, dependencies) {
      this._options = options;
      options.checkCRC = options.checkCRC !== false;
      this._hasIHDR = false;
      this._hasIEND = false;
      this._emittedHeadersFinished = false;
      this._palette = [];
      this._colorType = 0;
      this._chunks = {};
      this._chunks[constants.TYPE_IHDR] = this._handleIHDR.bind(this);
      this._chunks[constants.TYPE_IEND] = this._handleIEND.bind(this);
      this._chunks[constants.TYPE_IDAT] = this._handleIDAT.bind(this);
      this._chunks[constants.TYPE_PLTE] = this._handlePLTE.bind(this);
      this._chunks[constants.TYPE_tRNS] = this._handleTRNS.bind(this);
      this._chunks[constants.TYPE_gAMA] = this._handleGAMA.bind(this);
      this.read = dependencies.read;
      this.error = dependencies.error;
      this.metadata = dependencies.metadata;
      this.gamma = dependencies.gamma;
      this.transColor = dependencies.transColor;
      this.palette = dependencies.palette;
      this.parsed = dependencies.parsed;
      this.inflateData = dependencies.inflateData;
      this.finished = dependencies.finished;
      this.simpleTransparency = dependencies.simpleTransparency;
      this.headersFinished = dependencies.headersFinished || function() {
      };
    };
    Parser.prototype.start = function() {
      this.read(constants.PNG_SIGNATURE.length, this._parseSignature.bind(this));
    };
    Parser.prototype._parseSignature = function(data) {
      let signature = constants.PNG_SIGNATURE;
      for (let i = 0; i < signature.length; i++) {
        if (data[i] !== signature[i]) {
          this.error(new Error("Invalid file signature"));
          return;
        }
      }
      this.read(8, this._parseChunkBegin.bind(this));
    };
    Parser.prototype._parseChunkBegin = function(data) {
      let length = data.readUInt32BE(0);
      let type = data.readUInt32BE(4);
      let name = "";
      for (let i = 4; i < 8; i++) {
        name += String.fromCharCode(data[i]);
      }
      let ancillary = Boolean(data[4] & 32);
      if (!this._hasIHDR && type !== constants.TYPE_IHDR) {
        this.error(new Error("Expected IHDR on beggining"));
        return;
      }
      this._crc = new CrcCalculator();
      this._crc.write(Buffer.from(name));
      if (this._chunks[type]) {
        return this._chunks[type](length);
      }
      if (!ancillary) {
        this.error(new Error("Unsupported critical chunk type " + name));
        return;
      }
      this.read(length + 4, this._skipChunk.bind(this));
    };
    Parser.prototype._skipChunk = function() {
      this.read(8, this._parseChunkBegin.bind(this));
    };
    Parser.prototype._handleChunkEnd = function() {
      this.read(4, this._parseChunkEnd.bind(this));
    };
    Parser.prototype._parseChunkEnd = function(data) {
      let fileCrc = data.readInt32BE(0);
      let calcCrc = this._crc.crc32();
      if (this._options.checkCRC && calcCrc !== fileCrc) {
        this.error(new Error("Crc error - " + fileCrc + " - " + calcCrc));
        return;
      }
      if (!this._hasIEND) {
        this.read(8, this._parseChunkBegin.bind(this));
      }
    };
    Parser.prototype._handleIHDR = function(length) {
      this.read(length, this._parseIHDR.bind(this));
    };
    Parser.prototype._parseIHDR = function(data) {
      this._crc.write(data);
      let width = data.readUInt32BE(0);
      let height = data.readUInt32BE(4);
      let depth = data[8];
      let colorType = data[9];
      let compr = data[10];
      let filter = data[11];
      let interlace = data[12];
      if (depth !== 8 && depth !== 4 && depth !== 2 && depth !== 1 && depth !== 16) {
        this.error(new Error("Unsupported bit depth " + depth));
        return;
      }
      if (!(colorType in constants.COLORTYPE_TO_BPP_MAP)) {
        this.error(new Error("Unsupported color type"));
        return;
      }
      if (compr !== 0) {
        this.error(new Error("Unsupported compression method"));
        return;
      }
      if (filter !== 0) {
        this.error(new Error("Unsupported filter method"));
        return;
      }
      if (interlace !== 0 && interlace !== 1) {
        this.error(new Error("Unsupported interlace method"));
        return;
      }
      this._colorType = colorType;
      let bpp = constants.COLORTYPE_TO_BPP_MAP[this._colorType];
      this._hasIHDR = true;
      this.metadata({
        width,
        height,
        depth,
        interlace: Boolean(interlace),
        palette: Boolean(colorType & constants.COLORTYPE_PALETTE),
        color: Boolean(colorType & constants.COLORTYPE_COLOR),
        alpha: Boolean(colorType & constants.COLORTYPE_ALPHA),
        bpp,
        colorType
      });
      this._handleChunkEnd();
    };
    Parser.prototype._handlePLTE = function(length) {
      this.read(length, this._parsePLTE.bind(this));
    };
    Parser.prototype._parsePLTE = function(data) {
      this._crc.write(data);
      let entries = Math.floor(data.length / 3);
      for (let i = 0; i < entries; i++) {
        this._palette.push([data[i * 3], data[i * 3 + 1], data[i * 3 + 2], 255]);
      }
      this.palette(this._palette);
      this._handleChunkEnd();
    };
    Parser.prototype._handleTRNS = function(length) {
      this.simpleTransparency();
      this.read(length, this._parseTRNS.bind(this));
    };
    Parser.prototype._parseTRNS = function(data) {
      this._crc.write(data);
      if (this._colorType === constants.COLORTYPE_PALETTE_COLOR) {
        if (this._palette.length === 0) {
          this.error(new Error("Transparency chunk must be after palette"));
          return;
        }
        if (data.length > this._palette.length) {
          this.error(new Error("More transparent colors than palette size"));
          return;
        }
        for (let i = 0; i < data.length; i++) {
          this._palette[i][3] = data[i];
        }
        this.palette(this._palette);
      }
      if (this._colorType === constants.COLORTYPE_GRAYSCALE) {
        this.transColor([data.readUInt16BE(0)]);
      }
      if (this._colorType === constants.COLORTYPE_COLOR) {
        this.transColor([
          data.readUInt16BE(0),
          data.readUInt16BE(2),
          data.readUInt16BE(4)
        ]);
      }
      this._handleChunkEnd();
    };
    Parser.prototype._handleGAMA = function(length) {
      this.read(length, this._parseGAMA.bind(this));
    };
    Parser.prototype._parseGAMA = function(data) {
      this._crc.write(data);
      this.gamma(data.readUInt32BE(0) / constants.GAMMA_DIVISION);
      this._handleChunkEnd();
    };
    Parser.prototype._handleIDAT = function(length) {
      if (!this._emittedHeadersFinished) {
        this._emittedHeadersFinished = true;
        this.headersFinished();
      }
      this.read(-length, this._parseIDAT.bind(this, length));
    };
    Parser.prototype._parseIDAT = function(length, data) {
      this._crc.write(data);
      if (this._colorType === constants.COLORTYPE_PALETTE_COLOR && this._palette.length === 0) {
        throw new Error("Expected palette not found");
      }
      this.inflateData(data);
      let leftOverLength = length - data.length;
      if (leftOverLength > 0) {
        this._handleIDAT(leftOverLength);
      } else {
        this._handleChunkEnd();
      }
    };
    Parser.prototype._handleIEND = function(length) {
      this.read(length, this._parseIEND.bind(this));
    };
    Parser.prototype._parseIEND = function(data) {
      this._crc.write(data);
      this._hasIEND = true;
      this._handleChunkEnd();
      if (this.finished) {
        this.finished();
      }
    };
  }
});

// node_modules/pngjs/lib/bitmapper.js
var require_bitmapper = __commonJS({
  "node_modules/pngjs/lib/bitmapper.js"(exports2) {
    "use strict";
    var interlaceUtils = require_interlace();
    var pixelBppMapper = [
      // 0 - dummy entry
      function() {
      },
      // 1 - L
      // 0: 0, 1: 0, 2: 0, 3: 0xff
      function(pxData, data, pxPos, rawPos) {
        if (rawPos === data.length) {
          throw new Error("Ran out of data");
        }
        let pixel = data[rawPos];
        pxData[pxPos] = pixel;
        pxData[pxPos + 1] = pixel;
        pxData[pxPos + 2] = pixel;
        pxData[pxPos + 3] = 255;
      },
      // 2 - LA
      // 0: 0, 1: 0, 2: 0, 3: 1
      function(pxData, data, pxPos, rawPos) {
        if (rawPos + 1 >= data.length) {
          throw new Error("Ran out of data");
        }
        let pixel = data[rawPos];
        pxData[pxPos] = pixel;
        pxData[pxPos + 1] = pixel;
        pxData[pxPos + 2] = pixel;
        pxData[pxPos + 3] = data[rawPos + 1];
      },
      // 3 - RGB
      // 0: 0, 1: 1, 2: 2, 3: 0xff
      function(pxData, data, pxPos, rawPos) {
        if (rawPos + 2 >= data.length) {
          throw new Error("Ran out of data");
        }
        pxData[pxPos] = data[rawPos];
        pxData[pxPos + 1] = data[rawPos + 1];
        pxData[pxPos + 2] = data[rawPos + 2];
        pxData[pxPos + 3] = 255;
      },
      // 4 - RGBA
      // 0: 0, 1: 1, 2: 2, 3: 3
      function(pxData, data, pxPos, rawPos) {
        if (rawPos + 3 >= data.length) {
          throw new Error("Ran out of data");
        }
        pxData[pxPos] = data[rawPos];
        pxData[pxPos + 1] = data[rawPos + 1];
        pxData[pxPos + 2] = data[rawPos + 2];
        pxData[pxPos + 3] = data[rawPos + 3];
      }
    ];
    var pixelBppCustomMapper = [
      // 0 - dummy entry
      function() {
      },
      // 1 - L
      // 0: 0, 1: 0, 2: 0, 3: 0xff
      function(pxData, pixelData, pxPos, maxBit) {
        let pixel = pixelData[0];
        pxData[pxPos] = pixel;
        pxData[pxPos + 1] = pixel;
        pxData[pxPos + 2] = pixel;
        pxData[pxPos + 3] = maxBit;
      },
      // 2 - LA
      // 0: 0, 1: 0, 2: 0, 3: 1
      function(pxData, pixelData, pxPos) {
        let pixel = pixelData[0];
        pxData[pxPos] = pixel;
        pxData[pxPos + 1] = pixel;
        pxData[pxPos + 2] = pixel;
        pxData[pxPos + 3] = pixelData[1];
      },
      // 3 - RGB
      // 0: 0, 1: 1, 2: 2, 3: 0xff
      function(pxData, pixelData, pxPos, maxBit) {
        pxData[pxPos] = pixelData[0];
        pxData[pxPos + 1] = pixelData[1];
        pxData[pxPos + 2] = pixelData[2];
        pxData[pxPos + 3] = maxBit;
      },
      // 4 - RGBA
      // 0: 0, 1: 1, 2: 2, 3: 3
      function(pxData, pixelData, pxPos) {
        pxData[pxPos] = pixelData[0];
        pxData[pxPos + 1] = pixelData[1];
        pxData[pxPos + 2] = pixelData[2];
        pxData[pxPos + 3] = pixelData[3];
      }
    ];
    function bitRetriever(data, depth) {
      let leftOver = [];
      let i = 0;
      function split() {
        if (i === data.length) {
          throw new Error("Ran out of data");
        }
        let byte = data[i];
        i++;
        let byte8, byte7, byte6, byte5, byte4, byte3, byte2, byte1;
        switch (depth) {
          default:
            throw new Error("unrecognised depth");
          case 16:
            byte2 = data[i];
            i++;
            leftOver.push((byte << 8) + byte2);
            break;
          case 4:
            byte2 = byte & 15;
            byte1 = byte >> 4;
            leftOver.push(byte1, byte2);
            break;
          case 2:
            byte4 = byte & 3;
            byte3 = byte >> 2 & 3;
            byte2 = byte >> 4 & 3;
            byte1 = byte >> 6 & 3;
            leftOver.push(byte1, byte2, byte3, byte4);
            break;
          case 1:
            byte8 = byte & 1;
            byte7 = byte >> 1 & 1;
            byte6 = byte >> 2 & 1;
            byte5 = byte >> 3 & 1;
            byte4 = byte >> 4 & 1;
            byte3 = byte >> 5 & 1;
            byte2 = byte >> 6 & 1;
            byte1 = byte >> 7 & 1;
            leftOver.push(byte1, byte2, byte3, byte4, byte5, byte6, byte7, byte8);
            break;
        }
      }
      return {
        get: function(count) {
          while (leftOver.length < count) {
            split();
          }
          let returner = leftOver.slice(0, count);
          leftOver = leftOver.slice(count);
          return returner;
        },
        resetAfterLine: function() {
          leftOver.length = 0;
        },
        end: function() {
          if (i !== data.length) {
            throw new Error("extra data found");
          }
        }
      };
    }
    function mapImage8Bit(image, pxData, getPxPos, bpp, data, rawPos) {
      let imageWidth = image.width;
      let imageHeight = image.height;
      let imagePass = image.index;
      for (let y = 0; y < imageHeight; y++) {
        for (let x = 0; x < imageWidth; x++) {
          let pxPos = getPxPos(x, y, imagePass);
          pixelBppMapper[bpp](pxData, data, pxPos, rawPos);
          rawPos += bpp;
        }
      }
      return rawPos;
    }
    function mapImageCustomBit(image, pxData, getPxPos, bpp, bits, maxBit) {
      let imageWidth = image.width;
      let imageHeight = image.height;
      let imagePass = image.index;
      for (let y = 0; y < imageHeight; y++) {
        for (let x = 0; x < imageWidth; x++) {
          let pixelData = bits.get(bpp);
          let pxPos = getPxPos(x, y, imagePass);
          pixelBppCustomMapper[bpp](pxData, pixelData, pxPos, maxBit);
        }
        bits.resetAfterLine();
      }
    }
    exports2.dataToBitMap = function(data, bitmapInfo) {
      let width = bitmapInfo.width;
      let height = bitmapInfo.height;
      let depth = bitmapInfo.depth;
      let bpp = bitmapInfo.bpp;
      let interlace = bitmapInfo.interlace;
      let bits;
      if (depth !== 8) {
        bits = bitRetriever(data, depth);
      }
      let pxData;
      if (depth <= 8) {
        pxData = Buffer.alloc(width * height * 4);
      } else {
        pxData = new Uint16Array(width * height * 4);
      }
      let maxBit = Math.pow(2, depth) - 1;
      let rawPos = 0;
      let images;
      let getPxPos;
      if (interlace) {
        images = interlaceUtils.getImagePasses(width, height);
        getPxPos = interlaceUtils.getInterlaceIterator(width, height);
      } else {
        let nonInterlacedPxPos = 0;
        getPxPos = function() {
          let returner = nonInterlacedPxPos;
          nonInterlacedPxPos += 4;
          return returner;
        };
        images = [{ width, height }];
      }
      for (let imageIndex = 0; imageIndex < images.length; imageIndex++) {
        if (depth === 8) {
          rawPos = mapImage8Bit(
            images[imageIndex],
            pxData,
            getPxPos,
            bpp,
            data,
            rawPos
          );
        } else {
          mapImageCustomBit(
            images[imageIndex],
            pxData,
            getPxPos,
            bpp,
            bits,
            maxBit
          );
        }
      }
      if (depth === 8) {
        if (rawPos !== data.length) {
          throw new Error("extra data found");
        }
      } else {
        bits.end();
      }
      return pxData;
    };
  }
});

// node_modules/pngjs/lib/format-normaliser.js
var require_format_normaliser = __commonJS({
  "node_modules/pngjs/lib/format-normaliser.js"(exports2, module2) {
    "use strict";
    function dePalette(indata, outdata, width, height, palette) {
      let pxPos = 0;
      for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
          let color = palette[indata[pxPos]];
          if (!color) {
            throw new Error("index " + indata[pxPos] + " not in palette");
          }
          for (let i = 0; i < 4; i++) {
            outdata[pxPos + i] = color[i];
          }
          pxPos += 4;
        }
      }
    }
    function replaceTransparentColor(indata, outdata, width, height, transColor) {
      let pxPos = 0;
      for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
          let makeTrans = false;
          if (transColor.length === 1) {
            if (transColor[0] === indata[pxPos]) {
              makeTrans = true;
            }
          } else if (transColor[0] === indata[pxPos] && transColor[1] === indata[pxPos + 1] && transColor[2] === indata[pxPos + 2]) {
            makeTrans = true;
          }
          if (makeTrans) {
            for (let i = 0; i < 4; i++) {
              outdata[pxPos + i] = 0;
            }
          }
          pxPos += 4;
        }
      }
    }
    function scaleDepth(indata, outdata, width, height, depth) {
      let maxOutSample = 255;
      let maxInSample = Math.pow(2, depth) - 1;
      let pxPos = 0;
      for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
          for (let i = 0; i < 4; i++) {
            outdata[pxPos + i] = Math.floor(
              indata[pxPos + i] * maxOutSample / maxInSample + 0.5
            );
          }
          pxPos += 4;
        }
      }
    }
    module2.exports = function(indata, imageData, skipRescale = false) {
      let depth = imageData.depth;
      let width = imageData.width;
      let height = imageData.height;
      let colorType = imageData.colorType;
      let transColor = imageData.transColor;
      let palette = imageData.palette;
      let outdata = indata;
      if (colorType === 3) {
        dePalette(indata, outdata, width, height, palette);
      } else {
        if (transColor) {
          replaceTransparentColor(indata, outdata, width, height, transColor);
        }
        if (depth !== 8 && !skipRescale) {
          if (depth === 16) {
            outdata = Buffer.alloc(width * height * 4);
          }
          scaleDepth(indata, outdata, width, height, depth);
        }
      }
      return outdata;
    };
  }
});

// node_modules/pngjs/lib/parser-async.js
var require_parser_async = __commonJS({
  "node_modules/pngjs/lib/parser-async.js"(exports2, module2) {
    "use strict";
    var util = require("util");
    var zlib = require("zlib");
    var ChunkStream = require_chunkstream();
    var FilterAsync = require_filter_parse_async();
    var Parser = require_parser();
    var bitmapper = require_bitmapper();
    var formatNormaliser = require_format_normaliser();
    var ParserAsync = module2.exports = function(options) {
      ChunkStream.call(this);
      this._parser = new Parser(options, {
        read: this.read.bind(this),
        error: this._handleError.bind(this),
        metadata: this._handleMetaData.bind(this),
        gamma: this.emit.bind(this, "gamma"),
        palette: this._handlePalette.bind(this),
        transColor: this._handleTransColor.bind(this),
        finished: this._finished.bind(this),
        inflateData: this._inflateData.bind(this),
        simpleTransparency: this._simpleTransparency.bind(this),
        headersFinished: this._headersFinished.bind(this)
      });
      this._options = options;
      this.writable = true;
      this._parser.start();
    };
    util.inherits(ParserAsync, ChunkStream);
    ParserAsync.prototype._handleError = function(err) {
      this.emit("error", err);
      this.writable = false;
      this.destroy();
      if (this._inflate && this._inflate.destroy) {
        this._inflate.destroy();
      }
      if (this._filter) {
        this._filter.destroy();
        this._filter.on("error", function() {
        });
      }
      this.errord = true;
    };
    ParserAsync.prototype._inflateData = function(data) {
      if (!this._inflate) {
        if (this._bitmapInfo.interlace) {
          this._inflate = zlib.createInflate();
          this._inflate.on("error", this.emit.bind(this, "error"));
          this._filter.on("complete", this._complete.bind(this));
          this._inflate.pipe(this._filter);
        } else {
          let rowSize = (this._bitmapInfo.width * this._bitmapInfo.bpp * this._bitmapInfo.depth + 7 >> 3) + 1;
          let imageSize = rowSize * this._bitmapInfo.height;
          let chunkSize = Math.max(imageSize, zlib.Z_MIN_CHUNK);
          this._inflate = zlib.createInflate({ chunkSize });
          let leftToInflate = imageSize;
          let emitError = this.emit.bind(this, "error");
          this._inflate.on("error", function(err) {
            if (!leftToInflate) {
              return;
            }
            emitError(err);
          });
          this._filter.on("complete", this._complete.bind(this));
          let filterWrite = this._filter.write.bind(this._filter);
          this._inflate.on("data", function(chunk) {
            if (!leftToInflate) {
              return;
            }
            if (chunk.length > leftToInflate) {
              chunk = chunk.slice(0, leftToInflate);
            }
            leftToInflate -= chunk.length;
            filterWrite(chunk);
          });
          this._inflate.on("end", this._filter.end.bind(this._filter));
        }
      }
      this._inflate.write(data);
    };
    ParserAsync.prototype._handleMetaData = function(metaData) {
      this._metaData = metaData;
      this._bitmapInfo = Object.create(metaData);
      this._filter = new FilterAsync(this._bitmapInfo);
    };
    ParserAsync.prototype._handleTransColor = function(transColor) {
      this._bitmapInfo.transColor = transColor;
    };
    ParserAsync.prototype._handlePalette = function(palette) {
      this._bitmapInfo.palette = palette;
    };
    ParserAsync.prototype._simpleTransparency = function() {
      this._metaData.alpha = true;
    };
    ParserAsync.prototype._headersFinished = function() {
      this.emit("metadata", this._metaData);
    };
    ParserAsync.prototype._finished = function() {
      if (this.errord) {
        return;
      }
      if (!this._inflate) {
        this.emit("error", "No Inflate block");
      } else {
        this._inflate.end();
      }
    };
    ParserAsync.prototype._complete = function(filteredData) {
      if (this.errord) {
        return;
      }
      let normalisedBitmapData;
      try {
        let bitmapData = bitmapper.dataToBitMap(filteredData, this._bitmapInfo);
        normalisedBitmapData = formatNormaliser(
          bitmapData,
          this._bitmapInfo,
          this._options.skipRescale
        );
        bitmapData = null;
      } catch (ex) {
        this._handleError(ex);
        return;
      }
      this.emit("parsed", normalisedBitmapData);
    };
  }
});

// node_modules/pngjs/lib/bitpacker.js
var require_bitpacker = __commonJS({
  "node_modules/pngjs/lib/bitpacker.js"(exports2, module2) {
    "use strict";
    var constants = require_constants();
    module2.exports = function(dataIn, width, height, options) {
      let outHasAlpha = [constants.COLORTYPE_COLOR_ALPHA, constants.COLORTYPE_ALPHA].indexOf(
        options.colorType
      ) !== -1;
      if (options.colorType === options.inputColorType) {
        let bigEndian = (function() {
          let buffer = new ArrayBuffer(2);
          new DataView(buffer).setInt16(
            0,
            256,
            true
            /* littleEndian */
          );
          return new Int16Array(buffer)[0] !== 256;
        })();
        if (options.bitDepth === 8 || options.bitDepth === 16 && bigEndian) {
          return dataIn;
        }
      }
      let data = options.bitDepth !== 16 ? dataIn : new Uint16Array(dataIn.buffer);
      let maxValue = 255;
      let inBpp = constants.COLORTYPE_TO_BPP_MAP[options.inputColorType];
      if (inBpp === 4 && !options.inputHasAlpha) {
        inBpp = 3;
      }
      let outBpp = constants.COLORTYPE_TO_BPP_MAP[options.colorType];
      if (options.bitDepth === 16) {
        maxValue = 65535;
        outBpp *= 2;
      }
      let outData = Buffer.alloc(width * height * outBpp);
      let inIndex = 0;
      let outIndex = 0;
      let bgColor = options.bgColor || {};
      if (bgColor.red === void 0) {
        bgColor.red = maxValue;
      }
      if (bgColor.green === void 0) {
        bgColor.green = maxValue;
      }
      if (bgColor.blue === void 0) {
        bgColor.blue = maxValue;
      }
      function getRGBA() {
        let red;
        let green;
        let blue;
        let alpha = maxValue;
        switch (options.inputColorType) {
          case constants.COLORTYPE_COLOR_ALPHA:
            alpha = data[inIndex + 3];
            red = data[inIndex];
            green = data[inIndex + 1];
            blue = data[inIndex + 2];
            break;
          case constants.COLORTYPE_COLOR:
            red = data[inIndex];
            green = data[inIndex + 1];
            blue = data[inIndex + 2];
            break;
          case constants.COLORTYPE_ALPHA:
            alpha = data[inIndex + 1];
            red = data[inIndex];
            green = red;
            blue = red;
            break;
          case constants.COLORTYPE_GRAYSCALE:
            red = data[inIndex];
            green = red;
            blue = red;
            break;
          default:
            throw new Error(
              "input color type:" + options.inputColorType + " is not supported at present"
            );
        }
        if (options.inputHasAlpha) {
          if (!outHasAlpha) {
            alpha /= maxValue;
            red = Math.min(
              Math.max(Math.round((1 - alpha) * bgColor.red + alpha * red), 0),
              maxValue
            );
            green = Math.min(
              Math.max(Math.round((1 - alpha) * bgColor.green + alpha * green), 0),
              maxValue
            );
            blue = Math.min(
              Math.max(Math.round((1 - alpha) * bgColor.blue + alpha * blue), 0),
              maxValue
            );
          }
        }
        return { red, green, blue, alpha };
      }
      for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
          let rgba = getRGBA(data, inIndex);
          switch (options.colorType) {
            case constants.COLORTYPE_COLOR_ALPHA:
            case constants.COLORTYPE_COLOR:
              if (options.bitDepth === 8) {
                outData[outIndex] = rgba.red;
                outData[outIndex + 1] = rgba.green;
                outData[outIndex + 2] = rgba.blue;
                if (outHasAlpha) {
                  outData[outIndex + 3] = rgba.alpha;
                }
              } else {
                outData.writeUInt16BE(rgba.red, outIndex);
                outData.writeUInt16BE(rgba.green, outIndex + 2);
                outData.writeUInt16BE(rgba.blue, outIndex + 4);
                if (outHasAlpha) {
                  outData.writeUInt16BE(rgba.alpha, outIndex + 6);
                }
              }
              break;
            case constants.COLORTYPE_ALPHA:
            case constants.COLORTYPE_GRAYSCALE: {
              let grayscale = (rgba.red + rgba.green + rgba.blue) / 3;
              if (options.bitDepth === 8) {
                outData[outIndex] = grayscale;
                if (outHasAlpha) {
                  outData[outIndex + 1] = rgba.alpha;
                }
              } else {
                outData.writeUInt16BE(grayscale, outIndex);
                if (outHasAlpha) {
                  outData.writeUInt16BE(rgba.alpha, outIndex + 2);
                }
              }
              break;
            }
            default:
              throw new Error("unrecognised color Type " + options.colorType);
          }
          inIndex += inBpp;
          outIndex += outBpp;
        }
      }
      return outData;
    };
  }
});

// node_modules/pngjs/lib/filter-pack.js
var require_filter_pack = __commonJS({
  "node_modules/pngjs/lib/filter-pack.js"(exports2, module2) {
    "use strict";
    var paethPredictor = require_paeth_predictor();
    function filterNone(pxData, pxPos, byteWidth, rawData, rawPos) {
      for (let x = 0; x < byteWidth; x++) {
        rawData[rawPos + x] = pxData[pxPos + x];
      }
    }
    function filterSumNone(pxData, pxPos, byteWidth) {
      let sum = 0;
      let length = pxPos + byteWidth;
      for (let i = pxPos; i < length; i++) {
        sum += Math.abs(pxData[i]);
      }
      return sum;
    }
    function filterSub(pxData, pxPos, byteWidth, rawData, rawPos, bpp) {
      for (let x = 0; x < byteWidth; x++) {
        let left = x >= bpp ? pxData[pxPos + x - bpp] : 0;
        let val = pxData[pxPos + x] - left;
        rawData[rawPos + x] = val;
      }
    }
    function filterSumSub(pxData, pxPos, byteWidth, bpp) {
      let sum = 0;
      for (let x = 0; x < byteWidth; x++) {
        let left = x >= bpp ? pxData[pxPos + x - bpp] : 0;
        let val = pxData[pxPos + x] - left;
        sum += Math.abs(val);
      }
      return sum;
    }
    function filterUp(pxData, pxPos, byteWidth, rawData, rawPos) {
      for (let x = 0; x < byteWidth; x++) {
        let up = pxPos > 0 ? pxData[pxPos + x - byteWidth] : 0;
        let val = pxData[pxPos + x] - up;
        rawData[rawPos + x] = val;
      }
    }
    function filterSumUp(pxData, pxPos, byteWidth) {
      let sum = 0;
      let length = pxPos + byteWidth;
      for (let x = pxPos; x < length; x++) {
        let up = pxPos > 0 ? pxData[x - byteWidth] : 0;
        let val = pxData[x] - up;
        sum += Math.abs(val);
      }
      return sum;
    }
    function filterAvg(pxData, pxPos, byteWidth, rawData, rawPos, bpp) {
      for (let x = 0; x < byteWidth; x++) {
        let left = x >= bpp ? pxData[pxPos + x - bpp] : 0;
        let up = pxPos > 0 ? pxData[pxPos + x - byteWidth] : 0;
        let val = pxData[pxPos + x] - (left + up >> 1);
        rawData[rawPos + x] = val;
      }
    }
    function filterSumAvg(pxData, pxPos, byteWidth, bpp) {
      let sum = 0;
      for (let x = 0; x < byteWidth; x++) {
        let left = x >= bpp ? pxData[pxPos + x - bpp] : 0;
        let up = pxPos > 0 ? pxData[pxPos + x - byteWidth] : 0;
        let val = pxData[pxPos + x] - (left + up >> 1);
        sum += Math.abs(val);
      }
      return sum;
    }
    function filterPaeth(pxData, pxPos, byteWidth, rawData, rawPos, bpp) {
      for (let x = 0; x < byteWidth; x++) {
        let left = x >= bpp ? pxData[pxPos + x - bpp] : 0;
        let up = pxPos > 0 ? pxData[pxPos + x - byteWidth] : 0;
        let upleft = pxPos > 0 && x >= bpp ? pxData[pxPos + x - (byteWidth + bpp)] : 0;
        let val = pxData[pxPos + x] - paethPredictor(left, up, upleft);
        rawData[rawPos + x] = val;
      }
    }
    function filterSumPaeth(pxData, pxPos, byteWidth, bpp) {
      let sum = 0;
      for (let x = 0; x < byteWidth; x++) {
        let left = x >= bpp ? pxData[pxPos + x - bpp] : 0;
        let up = pxPos > 0 ? pxData[pxPos + x - byteWidth] : 0;
        let upleft = pxPos > 0 && x >= bpp ? pxData[pxPos + x - (byteWidth + bpp)] : 0;
        let val = pxData[pxPos + x] - paethPredictor(left, up, upleft);
        sum += Math.abs(val);
      }
      return sum;
    }
    var filters = {
      0: filterNone,
      1: filterSub,
      2: filterUp,
      3: filterAvg,
      4: filterPaeth
    };
    var filterSums = {
      0: filterSumNone,
      1: filterSumSub,
      2: filterSumUp,
      3: filterSumAvg,
      4: filterSumPaeth
    };
    module2.exports = function(pxData, width, height, options, bpp) {
      let filterTypes;
      if (!("filterType" in options) || options.filterType === -1) {
        filterTypes = [0, 1, 2, 3, 4];
      } else if (typeof options.filterType === "number") {
        filterTypes = [options.filterType];
      } else {
        throw new Error("unrecognised filter types");
      }
      if (options.bitDepth === 16) {
        bpp *= 2;
      }
      let byteWidth = width * bpp;
      let rawPos = 0;
      let pxPos = 0;
      let rawData = Buffer.alloc((byteWidth + 1) * height);
      let sel = filterTypes[0];
      for (let y = 0; y < height; y++) {
        if (filterTypes.length > 1) {
          let min = Infinity;
          for (let i = 0; i < filterTypes.length; i++) {
            let sum = filterSums[filterTypes[i]](pxData, pxPos, byteWidth, bpp);
            if (sum < min) {
              sel = filterTypes[i];
              min = sum;
            }
          }
        }
        rawData[rawPos] = sel;
        rawPos++;
        filters[sel](pxData, pxPos, byteWidth, rawData, rawPos, bpp);
        rawPos += byteWidth;
        pxPos += byteWidth;
      }
      return rawData;
    };
  }
});

// node_modules/pngjs/lib/packer.js
var require_packer = __commonJS({
  "node_modules/pngjs/lib/packer.js"(exports2, module2) {
    "use strict";
    var constants = require_constants();
    var CrcStream = require_crc();
    var bitPacker = require_bitpacker();
    var filter = require_filter_pack();
    var zlib = require("zlib");
    var Packer = module2.exports = function(options) {
      this._options = options;
      options.deflateChunkSize = options.deflateChunkSize || 32 * 1024;
      options.deflateLevel = options.deflateLevel != null ? options.deflateLevel : 9;
      options.deflateStrategy = options.deflateStrategy != null ? options.deflateStrategy : 3;
      options.inputHasAlpha = options.inputHasAlpha != null ? options.inputHasAlpha : true;
      options.deflateFactory = options.deflateFactory || zlib.createDeflate;
      options.bitDepth = options.bitDepth || 8;
      options.colorType = typeof options.colorType === "number" ? options.colorType : constants.COLORTYPE_COLOR_ALPHA;
      options.inputColorType = typeof options.inputColorType === "number" ? options.inputColorType : constants.COLORTYPE_COLOR_ALPHA;
      if ([
        constants.COLORTYPE_GRAYSCALE,
        constants.COLORTYPE_COLOR,
        constants.COLORTYPE_COLOR_ALPHA,
        constants.COLORTYPE_ALPHA
      ].indexOf(options.colorType) === -1) {
        throw new Error(
          "option color type:" + options.colorType + " is not supported at present"
        );
      }
      if ([
        constants.COLORTYPE_GRAYSCALE,
        constants.COLORTYPE_COLOR,
        constants.COLORTYPE_COLOR_ALPHA,
        constants.COLORTYPE_ALPHA
      ].indexOf(options.inputColorType) === -1) {
        throw new Error(
          "option input color type:" + options.inputColorType + " is not supported at present"
        );
      }
      if (options.bitDepth !== 8 && options.bitDepth !== 16) {
        throw new Error(
          "option bit depth:" + options.bitDepth + " is not supported at present"
        );
      }
    };
    Packer.prototype.getDeflateOptions = function() {
      return {
        chunkSize: this._options.deflateChunkSize,
        level: this._options.deflateLevel,
        strategy: this._options.deflateStrategy
      };
    };
    Packer.prototype.createDeflate = function() {
      return this._options.deflateFactory(this.getDeflateOptions());
    };
    Packer.prototype.filterData = function(data, width, height) {
      let packedData = bitPacker(data, width, height, this._options);
      let bpp = constants.COLORTYPE_TO_BPP_MAP[this._options.colorType];
      let filteredData = filter(packedData, width, height, this._options, bpp);
      return filteredData;
    };
    Packer.prototype._packChunk = function(type, data) {
      let len = data ? data.length : 0;
      let buf = Buffer.alloc(len + 12);
      buf.writeUInt32BE(len, 0);
      buf.writeUInt32BE(type, 4);
      if (data) {
        data.copy(buf, 8);
      }
      buf.writeInt32BE(
        CrcStream.crc32(buf.slice(4, buf.length - 4)),
        buf.length - 4
      );
      return buf;
    };
    Packer.prototype.packGAMA = function(gamma) {
      let buf = Buffer.alloc(4);
      buf.writeUInt32BE(Math.floor(gamma * constants.GAMMA_DIVISION), 0);
      return this._packChunk(constants.TYPE_gAMA, buf);
    };
    Packer.prototype.packIHDR = function(width, height) {
      let buf = Buffer.alloc(13);
      buf.writeUInt32BE(width, 0);
      buf.writeUInt32BE(height, 4);
      buf[8] = this._options.bitDepth;
      buf[9] = this._options.colorType;
      buf[10] = 0;
      buf[11] = 0;
      buf[12] = 0;
      return this._packChunk(constants.TYPE_IHDR, buf);
    };
    Packer.prototype.packIDAT = function(data) {
      return this._packChunk(constants.TYPE_IDAT, data);
    };
    Packer.prototype.packIEND = function() {
      return this._packChunk(constants.TYPE_IEND, null);
    };
  }
});

// node_modules/pngjs/lib/packer-async.js
var require_packer_async = __commonJS({
  "node_modules/pngjs/lib/packer-async.js"(exports2, module2) {
    "use strict";
    var util = require("util");
    var Stream = require("stream");
    var constants = require_constants();
    var Packer = require_packer();
    var PackerAsync = module2.exports = function(opt) {
      Stream.call(this);
      let options = opt || {};
      this._packer = new Packer(options);
      this._deflate = this._packer.createDeflate();
      this.readable = true;
    };
    util.inherits(PackerAsync, Stream);
    PackerAsync.prototype.pack = function(data, width, height, gamma) {
      this.emit("data", Buffer.from(constants.PNG_SIGNATURE));
      this.emit("data", this._packer.packIHDR(width, height));
      if (gamma) {
        this.emit("data", this._packer.packGAMA(gamma));
      }
      let filteredData = this._packer.filterData(data, width, height);
      this._deflate.on("error", this.emit.bind(this, "error"));
      this._deflate.on(
        "data",
        function(compressedData) {
          this.emit("data", this._packer.packIDAT(compressedData));
        }.bind(this)
      );
      this._deflate.on(
        "end",
        function() {
          this.emit("data", this._packer.packIEND());
          this.emit("end");
        }.bind(this)
      );
      this._deflate.end(filteredData);
    };
  }
});

// node_modules/pngjs/lib/sync-inflate.js
var require_sync_inflate = __commonJS({
  "node_modules/pngjs/lib/sync-inflate.js"(exports2, module2) {
    "use strict";
    var assert = require("assert").ok;
    var zlib = require("zlib");
    var util = require("util");
    var kMaxLength = require("buffer").kMaxLength;
    function Inflate(opts) {
      if (!(this instanceof Inflate)) {
        return new Inflate(opts);
      }
      if (opts && opts.chunkSize < zlib.Z_MIN_CHUNK) {
        opts.chunkSize = zlib.Z_MIN_CHUNK;
      }
      zlib.Inflate.call(this, opts);
      this._offset = this._offset === void 0 ? this._outOffset : this._offset;
      this._buffer = this._buffer || this._outBuffer;
      if (opts && opts.maxLength != null) {
        this._maxLength = opts.maxLength;
      }
    }
    function createInflate(opts) {
      return new Inflate(opts);
    }
    function _close(engine, callback) {
      if (callback) {
        process.nextTick(callback);
      }
      if (!engine._handle) {
        return;
      }
      engine._handle.close();
      engine._handle = null;
    }
    Inflate.prototype._processChunk = function(chunk, flushFlag, asyncCb) {
      if (typeof asyncCb === "function") {
        return zlib.Inflate._processChunk.call(this, chunk, flushFlag, asyncCb);
      }
      let self = this;
      let availInBefore = chunk && chunk.length;
      let availOutBefore = this._chunkSize - this._offset;
      let leftToInflate = this._maxLength;
      let inOff = 0;
      let buffers = [];
      let nread = 0;
      let error;
      this.on("error", function(err) {
        error = err;
      });
      function handleChunk(availInAfter, availOutAfter) {
        if (self._hadError) {
          return;
        }
        let have = availOutBefore - availOutAfter;
        assert(have >= 0, "have should not go down");
        if (have > 0) {
          let out = self._buffer.slice(self._offset, self._offset + have);
          self._offset += have;
          if (out.length > leftToInflate) {
            out = out.slice(0, leftToInflate);
          }
          buffers.push(out);
          nread += out.length;
          leftToInflate -= out.length;
          if (leftToInflate === 0) {
            return false;
          }
        }
        if (availOutAfter === 0 || self._offset >= self._chunkSize) {
          availOutBefore = self._chunkSize;
          self._offset = 0;
          self._buffer = Buffer.allocUnsafe(self._chunkSize);
        }
        if (availOutAfter === 0) {
          inOff += availInBefore - availInAfter;
          availInBefore = availInAfter;
          return true;
        }
        return false;
      }
      assert(this._handle, "zlib binding closed");
      let res;
      do {
        res = this._handle.writeSync(
          flushFlag,
          chunk,
          // in
          inOff,
          // in_off
          availInBefore,
          // in_len
          this._buffer,
          // out
          this._offset,
          //out_off
          availOutBefore
        );
        res = res || this._writeState;
      } while (!this._hadError && handleChunk(res[0], res[1]));
      if (this._hadError) {
        throw error;
      }
      if (nread >= kMaxLength) {
        _close(this);
        throw new RangeError(
          "Cannot create final Buffer. It would be larger than 0x" + kMaxLength.toString(16) + " bytes"
        );
      }
      let buf = Buffer.concat(buffers, nread);
      _close(this);
      return buf;
    };
    util.inherits(Inflate, zlib.Inflate);
    function zlibBufferSync(engine, buffer) {
      if (typeof buffer === "string") {
        buffer = Buffer.from(buffer);
      }
      if (!(buffer instanceof Buffer)) {
        throw new TypeError("Not a string or buffer");
      }
      let flushFlag = engine._finishFlushFlag;
      if (flushFlag == null) {
        flushFlag = zlib.Z_FINISH;
      }
      return engine._processChunk(buffer, flushFlag);
    }
    function inflateSync(buffer, opts) {
      return zlibBufferSync(new Inflate(opts), buffer);
    }
    module2.exports = exports2 = inflateSync;
    exports2.Inflate = Inflate;
    exports2.createInflate = createInflate;
    exports2.inflateSync = inflateSync;
  }
});

// node_modules/pngjs/lib/sync-reader.js
var require_sync_reader = __commonJS({
  "node_modules/pngjs/lib/sync-reader.js"(exports2, module2) {
    "use strict";
    var SyncReader = module2.exports = function(buffer) {
      this._buffer = buffer;
      this._reads = [];
    };
    SyncReader.prototype.read = function(length, callback) {
      this._reads.push({
        length: Math.abs(length),
        // if length < 0 then at most this length
        allowLess: length < 0,
        func: callback
      });
    };
    SyncReader.prototype.process = function() {
      while (this._reads.length > 0 && this._buffer.length) {
        let read = this._reads[0];
        if (this._buffer.length && (this._buffer.length >= read.length || read.allowLess)) {
          this._reads.shift();
          let buf = this._buffer;
          this._buffer = buf.slice(read.length);
          read.func.call(this, buf.slice(0, read.length));
        } else {
          break;
        }
      }
      if (this._reads.length > 0) {
        throw new Error("There are some read requests waitng on finished stream");
      }
      if (this._buffer.length > 0) {
        throw new Error("unrecognised content at end of stream");
      }
    };
  }
});

// node_modules/pngjs/lib/filter-parse-sync.js
var require_filter_parse_sync = __commonJS({
  "node_modules/pngjs/lib/filter-parse-sync.js"(exports2) {
    "use strict";
    var SyncReader = require_sync_reader();
    var Filter = require_filter_parse();
    exports2.process = function(inBuffer, bitmapInfo) {
      let outBuffers = [];
      let reader = new SyncReader(inBuffer);
      let filter = new Filter(bitmapInfo, {
        read: reader.read.bind(reader),
        write: function(bufferPart) {
          outBuffers.push(bufferPart);
        },
        complete: function() {
        }
      });
      filter.start();
      reader.process();
      return Buffer.concat(outBuffers);
    };
  }
});

// node_modules/pngjs/lib/parser-sync.js
var require_parser_sync = __commonJS({
  "node_modules/pngjs/lib/parser-sync.js"(exports2, module2) {
    "use strict";
    var hasSyncZlib = true;
    var zlib = require("zlib");
    var inflateSync = require_sync_inflate();
    if (!zlib.deflateSync) {
      hasSyncZlib = false;
    }
    var SyncReader = require_sync_reader();
    var FilterSync = require_filter_parse_sync();
    var Parser = require_parser();
    var bitmapper = require_bitmapper();
    var formatNormaliser = require_format_normaliser();
    module2.exports = function(buffer, options) {
      if (!hasSyncZlib) {
        throw new Error(
          "To use the sync capability of this library in old node versions, please pin pngjs to v2.3.0"
        );
      }
      let err;
      function handleError(_err_) {
        err = _err_;
      }
      let metaData;
      function handleMetaData(_metaData_) {
        metaData = _metaData_;
      }
      function handleTransColor(transColor) {
        metaData.transColor = transColor;
      }
      function handlePalette(palette) {
        metaData.palette = palette;
      }
      function handleSimpleTransparency() {
        metaData.alpha = true;
      }
      let gamma;
      function handleGamma(_gamma_) {
        gamma = _gamma_;
      }
      let inflateDataList = [];
      function handleInflateData(inflatedData2) {
        inflateDataList.push(inflatedData2);
      }
      let reader = new SyncReader(buffer);
      let parser = new Parser(options, {
        read: reader.read.bind(reader),
        error: handleError,
        metadata: handleMetaData,
        gamma: handleGamma,
        palette: handlePalette,
        transColor: handleTransColor,
        inflateData: handleInflateData,
        simpleTransparency: handleSimpleTransparency
      });
      parser.start();
      reader.process();
      if (err) {
        throw err;
      }
      let inflateData = Buffer.concat(inflateDataList);
      inflateDataList.length = 0;
      let inflatedData;
      if (metaData.interlace) {
        inflatedData = zlib.inflateSync(inflateData);
      } else {
        let rowSize = (metaData.width * metaData.bpp * metaData.depth + 7 >> 3) + 1;
        let imageSize = rowSize * metaData.height;
        inflatedData = inflateSync(inflateData, {
          chunkSize: imageSize,
          maxLength: imageSize
        });
      }
      inflateData = null;
      if (!inflatedData || !inflatedData.length) {
        throw new Error("bad png - invalid inflate data response");
      }
      let unfilteredData = FilterSync.process(inflatedData, metaData);
      inflateData = null;
      let bitmapData = bitmapper.dataToBitMap(unfilteredData, metaData);
      unfilteredData = null;
      let normalisedBitmapData = formatNormaliser(
        bitmapData,
        metaData,
        options.skipRescale
      );
      metaData.data = normalisedBitmapData;
      metaData.gamma = gamma || 0;
      return metaData;
    };
  }
});

// node_modules/pngjs/lib/packer-sync.js
var require_packer_sync = __commonJS({
  "node_modules/pngjs/lib/packer-sync.js"(exports2, module2) {
    "use strict";
    var hasSyncZlib = true;
    var zlib = require("zlib");
    if (!zlib.deflateSync) {
      hasSyncZlib = false;
    }
    var constants = require_constants();
    var Packer = require_packer();
    module2.exports = function(metaData, opt) {
      if (!hasSyncZlib) {
        throw new Error(
          "To use the sync capability of this library in old node versions, please pin pngjs to v2.3.0"
        );
      }
      let options = opt || {};
      let packer = new Packer(options);
      let chunks = [];
      chunks.push(Buffer.from(constants.PNG_SIGNATURE));
      chunks.push(packer.packIHDR(metaData.width, metaData.height));
      if (metaData.gamma) {
        chunks.push(packer.packGAMA(metaData.gamma));
      }
      let filteredData = packer.filterData(
        metaData.data,
        metaData.width,
        metaData.height
      );
      let compressedData = zlib.deflateSync(
        filteredData,
        packer.getDeflateOptions()
      );
      filteredData = null;
      if (!compressedData || !compressedData.length) {
        throw new Error("bad png - invalid compressed data response");
      }
      chunks.push(packer.packIDAT(compressedData));
      chunks.push(packer.packIEND());
      return Buffer.concat(chunks);
    };
  }
});

// node_modules/pngjs/lib/png-sync.js
var require_png_sync = __commonJS({
  "node_modules/pngjs/lib/png-sync.js"(exports2) {
    "use strict";
    var parse = require_parser_sync();
    var pack = require_packer_sync();
    exports2.read = function(buffer, options) {
      return parse(buffer, options || {});
    };
    exports2.write = function(png, options) {
      return pack(png, options);
    };
  }
});

// node_modules/pngjs/lib/png.js
var require_png = __commonJS({
  "node_modules/pngjs/lib/png.js"(exports2) {
    "use strict";
    var util = require("util");
    var Stream = require("stream");
    var Parser = require_parser_async();
    var Packer = require_packer_async();
    var PNGSync = require_png_sync();
    var PNG = exports2.PNG = function(options) {
      Stream.call(this);
      options = options || {};
      this.width = options.width | 0;
      this.height = options.height | 0;
      this.data = this.width > 0 && this.height > 0 ? Buffer.alloc(4 * this.width * this.height) : null;
      if (options.fill && this.data) {
        this.data.fill(0);
      }
      this.gamma = 0;
      this.readable = this.writable = true;
      this._parser = new Parser(options);
      this._parser.on("error", this.emit.bind(this, "error"));
      this._parser.on("close", this._handleClose.bind(this));
      this._parser.on("metadata", this._metadata.bind(this));
      this._parser.on("gamma", this._gamma.bind(this));
      this._parser.on(
        "parsed",
        function(data) {
          this.data = data;
          this.emit("parsed", data);
        }.bind(this)
      );
      this._packer = new Packer(options);
      this._packer.on("data", this.emit.bind(this, "data"));
      this._packer.on("end", this.emit.bind(this, "end"));
      this._parser.on("close", this._handleClose.bind(this));
      this._packer.on("error", this.emit.bind(this, "error"));
    };
    util.inherits(PNG, Stream);
    PNG.sync = PNGSync;
    PNG.prototype.pack = function() {
      if (!this.data || !this.data.length) {
        this.emit("error", "No data provided");
        return this;
      }
      process.nextTick(
        function() {
          this._packer.pack(this.data, this.width, this.height, this.gamma);
        }.bind(this)
      );
      return this;
    };
    PNG.prototype.parse = function(data, callback) {
      if (callback) {
        let onParsed, onError;
        onParsed = function(parsedData) {
          this.removeListener("error", onError);
          this.data = parsedData;
          callback(null, this);
        }.bind(this);
        onError = function(err) {
          this.removeListener("parsed", onParsed);
          callback(err, null);
        }.bind(this);
        this.once("parsed", onParsed);
        this.once("error", onError);
      }
      this.end(data);
      return this;
    };
    PNG.prototype.write = function(data) {
      this._parser.write(data);
      return true;
    };
    PNG.prototype.end = function(data) {
      this._parser.end(data);
    };
    PNG.prototype._metadata = function(metadata) {
      this.width = metadata.width;
      this.height = metadata.height;
      this.emit("metadata", metadata);
    };
    PNG.prototype._gamma = function(gamma) {
      this.gamma = gamma;
    };
    PNG.prototype._handleClose = function() {
      if (!this._parser.writable && !this._packer.readable) {
        this.emit("close");
      }
    };
    PNG.bitblt = function(src, dst, srcX, srcY, width, height, deltaX, deltaY) {
      srcX |= 0;
      srcY |= 0;
      width |= 0;
      height |= 0;
      deltaX |= 0;
      deltaY |= 0;
      if (srcX > src.width || srcY > src.height || srcX + width > src.width || srcY + height > src.height) {
        throw new Error("bitblt reading outside image");
      }
      if (deltaX > dst.width || deltaY > dst.height || deltaX + width > dst.width || deltaY + height > dst.height) {
        throw new Error("bitblt writing outside image");
      }
      for (let y = 0; y < height; y++) {
        src.data.copy(
          dst.data,
          (deltaY + y) * dst.width + deltaX << 2,
          (srcY + y) * src.width + srcX << 2,
          (srcY + y) * src.width + srcX + width << 2
        );
      }
    };
    PNG.prototype.bitblt = function(dst, srcX, srcY, width, height, deltaX, deltaY) {
      PNG.bitblt(this, dst, srcX, srcY, width, height, deltaX, deltaY);
      return this;
    };
    PNG.adjustGamma = function(src) {
      if (src.gamma) {
        for (let y = 0; y < src.height; y++) {
          for (let x = 0; x < src.width; x++) {
            let idx = src.width * y + x << 2;
            for (let i = 0; i < 3; i++) {
              let sample = src.data[idx + i] / 255;
              sample = Math.pow(sample, 1 / 2.2 / src.gamma);
              src.data[idx + i] = Math.round(sample * 255);
            }
          }
        }
        src.gamma = 0;
      }
    };
    PNG.prototype.adjustGamma = function() {
      PNG.adjustGamma(this);
    };
  }
});

// node_modules/jpeg-js/lib/encoder.js
var require_encoder = __commonJS({
  "node_modules/jpeg-js/lib/encoder.js"(exports2, module2) {
    var btoa = btoa || function(buf) {
      return Buffer.from(buf).toString("base64");
    };
    function JPEGEncoder(quality) {
      var self = this;
      var fround = Math.round;
      var ffloor = Math.floor;
      var YTable = new Array(64);
      var UVTable = new Array(64);
      var fdtbl_Y = new Array(64);
      var fdtbl_UV = new Array(64);
      var YDC_HT;
      var UVDC_HT;
      var YAC_HT;
      var UVAC_HT;
      var bitcode = new Array(65535);
      var category = new Array(65535);
      var outputfDCTQuant = new Array(64);
      var DU = new Array(64);
      var byteout = [];
      var bytenew = 0;
      var bytepos = 7;
      var YDU = new Array(64);
      var UDU = new Array(64);
      var VDU = new Array(64);
      var clt = new Array(256);
      var RGB_YUV_TABLE = new Array(2048);
      var currentQuality;
      var ZigZag = [
        0,
        1,
        5,
        6,
        14,
        15,
        27,
        28,
        2,
        4,
        7,
        13,
        16,
        26,
        29,
        42,
        3,
        8,
        12,
        17,
        25,
        30,
        41,
        43,
        9,
        11,
        18,
        24,
        31,
        40,
        44,
        53,
        10,
        19,
        23,
        32,
        39,
        45,
        52,
        54,
        20,
        22,
        33,
        38,
        46,
        51,
        55,
        60,
        21,
        34,
        37,
        47,
        50,
        56,
        59,
        61,
        35,
        36,
        48,
        49,
        57,
        58,
        62,
        63
      ];
      var std_dc_luminance_nrcodes = [0, 0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0];
      var std_dc_luminance_values = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
      var std_ac_luminance_nrcodes = [0, 0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 125];
      var std_ac_luminance_values = [
        1,
        2,
        3,
        0,
        4,
        17,
        5,
        18,
        33,
        49,
        65,
        6,
        19,
        81,
        97,
        7,
        34,
        113,
        20,
        50,
        129,
        145,
        161,
        8,
        35,
        66,
        177,
        193,
        21,
        82,
        209,
        240,
        36,
        51,
        98,
        114,
        130,
        9,
        10,
        22,
        23,
        24,
        25,
        26,
        37,
        38,
        39,
        40,
        41,
        42,
        52,
        53,
        54,
        55,
        56,
        57,
        58,
        67,
        68,
        69,
        70,
        71,
        72,
        73,
        74,
        83,
        84,
        85,
        86,
        87,
        88,
        89,
        90,
        99,
        100,
        101,
        102,
        103,
        104,
        105,
        106,
        115,
        116,
        117,
        118,
        119,
        120,
        121,
        122,
        131,
        132,
        133,
        134,
        135,
        136,
        137,
        138,
        146,
        147,
        148,
        149,
        150,
        151,
        152,
        153,
        154,
        162,
        163,
        164,
        165,
        166,
        167,
        168,
        169,
        170,
        178,
        179,
        180,
        181,
        182,
        183,
        184,
        185,
        186,
        194,
        195,
        196,
        197,
        198,
        199,
        200,
        201,
        202,
        210,
        211,
        212,
        213,
        214,
        215,
        216,
        217,
        218,
        225,
        226,
        227,
        228,
        229,
        230,
        231,
        232,
        233,
        234,
        241,
        242,
        243,
        244,
        245,
        246,
        247,
        248,
        249,
        250
      ];
      var std_dc_chrominance_nrcodes = [0, 0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0];
      var std_dc_chrominance_values = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
      var std_ac_chrominance_nrcodes = [0, 0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 119];
      var std_ac_chrominance_values = [
        0,
        1,
        2,
        3,
        17,
        4,
        5,
        33,
        49,
        6,
        18,
        65,
        81,
        7,
        97,
        113,
        19,
        34,
        50,
        129,
        8,
        20,
        66,
        145,
        161,
        177,
        193,
        9,
        35,
        51,
        82,
        240,
        21,
        98,
        114,
        209,
        10,
        22,
        36,
        52,
        225,
        37,
        241,
        23,
        24,
        25,
        26,
        38,
        39,
        40,
        41,
        42,
        53,
        54,
        55,
        56,
        57,
        58,
        67,
        68,
        69,
        70,
        71,
        72,
        73,
        74,
        83,
        84,
        85,
        86,
        87,
        88,
        89,
        90,
        99,
        100,
        101,
        102,
        103,
        104,
        105,
        106,
        115,
        116,
        117,
        118,
        119,
        120,
        121,
        122,
        130,
        131,
        132,
        133,
        134,
        135,
        136,
        137,
        138,
        146,
        147,
        148,
        149,
        150,
        151,
        152,
        153,
        154,
        162,
        163,
        164,
        165,
        166,
        167,
        168,
        169,
        170,
        178,
        179,
        180,
        181,
        182,
        183,
        184,
        185,
        186,
        194,
        195,
        196,
        197,
        198,
        199,
        200,
        201,
        202,
        210,
        211,
        212,
        213,
        214,
        215,
        216,
        217,
        218,
        226,
        227,
        228,
        229,
        230,
        231,
        232,
        233,
        234,
        242,
        243,
        244,
        245,
        246,
        247,
        248,
        249,
        250
      ];
      function initQuantTables(sf) {
        var YQT = [
          16,
          11,
          10,
          16,
          24,
          40,
          51,
          61,
          12,
          12,
          14,
          19,
          26,
          58,
          60,
          55,
          14,
          13,
          16,
          24,
          40,
          57,
          69,
          56,
          14,
          17,
          22,
          29,
          51,
          87,
          80,
          62,
          18,
          22,
          37,
          56,
          68,
          109,
          103,
          77,
          24,
          35,
          55,
          64,
          81,
          104,
          113,
          92,
          49,
          64,
          78,
          87,
          103,
          121,
          120,
          101,
          72,
          92,
          95,
          98,
          112,
          100,
          103,
          99
        ];
        for (var i = 0; i < 64; i++) {
          var t = ffloor((YQT[i] * sf + 50) / 100);
          if (t < 1) {
            t = 1;
          } else if (t > 255) {
            t = 255;
          }
          YTable[ZigZag[i]] = t;
        }
        var UVQT = [
          17,
          18,
          24,
          47,
          99,
          99,
          99,
          99,
          18,
          21,
          26,
          66,
          99,
          99,
          99,
          99,
          24,
          26,
          56,
          99,
          99,
          99,
          99,
          99,
          47,
          66,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99,
          99
        ];
        for (var j = 0; j < 64; j++) {
          var u = ffloor((UVQT[j] * sf + 50) / 100);
          if (u < 1) {
            u = 1;
          } else if (u > 255) {
            u = 255;
          }
          UVTable[ZigZag[j]] = u;
        }
        var aasf = [
          1,
          1.387039845,
          1.306562965,
          1.175875602,
          1,
          0.785694958,
          0.5411961,
          0.275899379
        ];
        var k = 0;
        for (var row = 0; row < 8; row++) {
          for (var col = 0; col < 8; col++) {
            fdtbl_Y[k] = 1 / (YTable[ZigZag[k]] * aasf[row] * aasf[col] * 8);
            fdtbl_UV[k] = 1 / (UVTable[ZigZag[k]] * aasf[row] * aasf[col] * 8);
            k++;
          }
        }
      }
      function computeHuffmanTbl(nrcodes, std_table) {
        var codevalue = 0;
        var pos_in_table = 0;
        var HT = new Array();
        for (var k = 1; k <= 16; k++) {
          for (var j = 1; j <= nrcodes[k]; j++) {
            HT[std_table[pos_in_table]] = [];
            HT[std_table[pos_in_table]][0] = codevalue;
            HT[std_table[pos_in_table]][1] = k;
            pos_in_table++;
            codevalue++;
          }
          codevalue *= 2;
        }
        return HT;
      }
      function initHuffmanTbl() {
        YDC_HT = computeHuffmanTbl(std_dc_luminance_nrcodes, std_dc_luminance_values);
        UVDC_HT = computeHuffmanTbl(std_dc_chrominance_nrcodes, std_dc_chrominance_values);
        YAC_HT = computeHuffmanTbl(std_ac_luminance_nrcodes, std_ac_luminance_values);
        UVAC_HT = computeHuffmanTbl(std_ac_chrominance_nrcodes, std_ac_chrominance_values);
      }
      function initCategoryNumber() {
        var nrlower = 1;
        var nrupper = 2;
        for (var cat = 1; cat <= 15; cat++) {
          for (var nr = nrlower; nr < nrupper; nr++) {
            category[32767 + nr] = cat;
            bitcode[32767 + nr] = [];
            bitcode[32767 + nr][1] = cat;
            bitcode[32767 + nr][0] = nr;
          }
          for (var nrneg = -(nrupper - 1); nrneg <= -nrlower; nrneg++) {
            category[32767 + nrneg] = cat;
            bitcode[32767 + nrneg] = [];
            bitcode[32767 + nrneg][1] = cat;
            bitcode[32767 + nrneg][0] = nrupper - 1 + nrneg;
          }
          nrlower <<= 1;
          nrupper <<= 1;
        }
      }
      function initRGBYUVTable() {
        for (var i = 0; i < 256; i++) {
          RGB_YUV_TABLE[i] = 19595 * i;
          RGB_YUV_TABLE[i + 256 >> 0] = 38470 * i;
          RGB_YUV_TABLE[i + 512 >> 0] = 7471 * i + 32768;
          RGB_YUV_TABLE[i + 768 >> 0] = -11059 * i;
          RGB_YUV_TABLE[i + 1024 >> 0] = -21709 * i;
          RGB_YUV_TABLE[i + 1280 >> 0] = 32768 * i + 8421375;
          RGB_YUV_TABLE[i + 1536 >> 0] = -27439 * i;
          RGB_YUV_TABLE[i + 1792 >> 0] = -5329 * i;
        }
      }
      function writeBits(bs) {
        var value = bs[0];
        var posval = bs[1] - 1;
        while (posval >= 0) {
          if (value & 1 << posval) {
            bytenew |= 1 << bytepos;
          }
          posval--;
          bytepos--;
          if (bytepos < 0) {
            if (bytenew == 255) {
              writeByte(255);
              writeByte(0);
            } else {
              writeByte(bytenew);
            }
            bytepos = 7;
            bytenew = 0;
          }
        }
      }
      function writeByte(value) {
        byteout.push(value);
      }
      function writeWord(value) {
        writeByte(value >> 8 & 255);
        writeByte(value & 255);
      }
      function fDCTQuant(data, fdtbl) {
        var d0, d1, d2, d3, d4, d5, d6, d7;
        var dataOff = 0;
        var i;
        var I8 = 8;
        var I64 = 64;
        for (i = 0; i < I8; ++i) {
          d0 = data[dataOff];
          d1 = data[dataOff + 1];
          d2 = data[dataOff + 2];
          d3 = data[dataOff + 3];
          d4 = data[dataOff + 4];
          d5 = data[dataOff + 5];
          d6 = data[dataOff + 6];
          d7 = data[dataOff + 7];
          var tmp0 = d0 + d7;
          var tmp7 = d0 - d7;
          var tmp1 = d1 + d6;
          var tmp6 = d1 - d6;
          var tmp2 = d2 + d5;
          var tmp5 = d2 - d5;
          var tmp3 = d3 + d4;
          var tmp4 = d3 - d4;
          var tmp10 = tmp0 + tmp3;
          var tmp13 = tmp0 - tmp3;
          var tmp11 = tmp1 + tmp2;
          var tmp12 = tmp1 - tmp2;
          data[dataOff] = tmp10 + tmp11;
          data[dataOff + 4] = tmp10 - tmp11;
          var z1 = (tmp12 + tmp13) * 0.707106781;
          data[dataOff + 2] = tmp13 + z1;
          data[dataOff + 6] = tmp13 - z1;
          tmp10 = tmp4 + tmp5;
          tmp11 = tmp5 + tmp6;
          tmp12 = tmp6 + tmp7;
          var z5 = (tmp10 - tmp12) * 0.382683433;
          var z2 = 0.5411961 * tmp10 + z5;
          var z4 = 1.306562965 * tmp12 + z5;
          var z3 = tmp11 * 0.707106781;
          var z11 = tmp7 + z3;
          var z13 = tmp7 - z3;
          data[dataOff + 5] = z13 + z2;
          data[dataOff + 3] = z13 - z2;
          data[dataOff + 1] = z11 + z4;
          data[dataOff + 7] = z11 - z4;
          dataOff += 8;
        }
        dataOff = 0;
        for (i = 0; i < I8; ++i) {
          d0 = data[dataOff];
          d1 = data[dataOff + 8];
          d2 = data[dataOff + 16];
          d3 = data[dataOff + 24];
          d4 = data[dataOff + 32];
          d5 = data[dataOff + 40];
          d6 = data[dataOff + 48];
          d7 = data[dataOff + 56];
          var tmp0p2 = d0 + d7;
          var tmp7p2 = d0 - d7;
          var tmp1p2 = d1 + d6;
          var tmp6p2 = d1 - d6;
          var tmp2p2 = d2 + d5;
          var tmp5p2 = d2 - d5;
          var tmp3p2 = d3 + d4;
          var tmp4p2 = d3 - d4;
          var tmp10p2 = tmp0p2 + tmp3p2;
          var tmp13p2 = tmp0p2 - tmp3p2;
          var tmp11p2 = tmp1p2 + tmp2p2;
          var tmp12p2 = tmp1p2 - tmp2p2;
          data[dataOff] = tmp10p2 + tmp11p2;
          data[dataOff + 32] = tmp10p2 - tmp11p2;
          var z1p2 = (tmp12p2 + tmp13p2) * 0.707106781;
          data[dataOff + 16] = tmp13p2 + z1p2;
          data[dataOff + 48] = tmp13p2 - z1p2;
          tmp10p2 = tmp4p2 + tmp5p2;
          tmp11p2 = tmp5p2 + tmp6p2;
          tmp12p2 = tmp6p2 + tmp7p2;
          var z5p2 = (tmp10p2 - tmp12p2) * 0.382683433;
          var z2p2 = 0.5411961 * tmp10p2 + z5p2;
          var z4p2 = 1.306562965 * tmp12p2 + z5p2;
          var z3p2 = tmp11p2 * 0.707106781;
          var z11p2 = tmp7p2 + z3p2;
          var z13p2 = tmp7p2 - z3p2;
          data[dataOff + 40] = z13p2 + z2p2;
          data[dataOff + 24] = z13p2 - z2p2;
          data[dataOff + 8] = z11p2 + z4p2;
          data[dataOff + 56] = z11p2 - z4p2;
          dataOff++;
        }
        var fDCTQuant2;
        for (i = 0; i < I64; ++i) {
          fDCTQuant2 = data[i] * fdtbl[i];
          outputfDCTQuant[i] = fDCTQuant2 > 0 ? fDCTQuant2 + 0.5 | 0 : fDCTQuant2 - 0.5 | 0;
        }
        return outputfDCTQuant;
      }
      function writeAPP0() {
        writeWord(65504);
        writeWord(16);
        writeByte(74);
        writeByte(70);
        writeByte(73);
        writeByte(70);
        writeByte(0);
        writeByte(1);
        writeByte(1);
        writeByte(0);
        writeWord(1);
        writeWord(1);
        writeByte(0);
        writeByte(0);
      }
      function writeAPP1(exifBuffer) {
        if (!exifBuffer) return;
        writeWord(65505);
        if (exifBuffer[0] === 69 && exifBuffer[1] === 120 && exifBuffer[2] === 105 && exifBuffer[3] === 102) {
          writeWord(exifBuffer.length + 2);
        } else {
          writeWord(exifBuffer.length + 5 + 2);
          writeByte(69);
          writeByte(120);
          writeByte(105);
          writeByte(102);
          writeByte(0);
        }
        for (var i = 0; i < exifBuffer.length; i++) {
          writeByte(exifBuffer[i]);
        }
      }
      function writeSOF0(width, height) {
        writeWord(65472);
        writeWord(17);
        writeByte(8);
        writeWord(height);
        writeWord(width);
        writeByte(3);
        writeByte(1);
        writeByte(17);
        writeByte(0);
        writeByte(2);
        writeByte(17);
        writeByte(1);
        writeByte(3);
        writeByte(17);
        writeByte(1);
      }
      function writeDQT() {
        writeWord(65499);
        writeWord(132);
        writeByte(0);
        for (var i = 0; i < 64; i++) {
          writeByte(YTable[i]);
        }
        writeByte(1);
        for (var j = 0; j < 64; j++) {
          writeByte(UVTable[j]);
        }
      }
      function writeDHT() {
        writeWord(65476);
        writeWord(418);
        writeByte(0);
        for (var i = 0; i < 16; i++) {
          writeByte(std_dc_luminance_nrcodes[i + 1]);
        }
        for (var j = 0; j <= 11; j++) {
          writeByte(std_dc_luminance_values[j]);
        }
        writeByte(16);
        for (var k = 0; k < 16; k++) {
          writeByte(std_ac_luminance_nrcodes[k + 1]);
        }
        for (var l = 0; l <= 161; l++) {
          writeByte(std_ac_luminance_values[l]);
        }
        writeByte(1);
        for (var m = 0; m < 16; m++) {
          writeByte(std_dc_chrominance_nrcodes[m + 1]);
        }
        for (var n = 0; n <= 11; n++) {
          writeByte(std_dc_chrominance_values[n]);
        }
        writeByte(17);
        for (var o = 0; o < 16; o++) {
          writeByte(std_ac_chrominance_nrcodes[o + 1]);
        }
        for (var p = 0; p <= 161; p++) {
          writeByte(std_ac_chrominance_values[p]);
        }
      }
      function writeCOM(comments) {
        if (typeof comments === "undefined" || comments.constructor !== Array) return;
        comments.forEach((e) => {
          if (typeof e !== "string") return;
          writeWord(65534);
          var l = e.length;
          writeWord(l + 2);
          var i;
          for (i = 0; i < l; i++)
            writeByte(e.charCodeAt(i));
        });
      }
      function writeSOS() {
        writeWord(65498);
        writeWord(12);
        writeByte(3);
        writeByte(1);
        writeByte(0);
        writeByte(2);
        writeByte(17);
        writeByte(3);
        writeByte(17);
        writeByte(0);
        writeByte(63);
        writeByte(0);
      }
      function processDU(CDU, fdtbl, DC, HTDC, HTAC) {
        var EOB = HTAC[0];
        var M16zeroes = HTAC[240];
        var pos;
        var I16 = 16;
        var I63 = 63;
        var I64 = 64;
        var DU_DCT = fDCTQuant(CDU, fdtbl);
        for (var j = 0; j < I64; ++j) {
          DU[ZigZag[j]] = DU_DCT[j];
        }
        var Diff = DU[0] - DC;
        DC = DU[0];
        if (Diff == 0) {
          writeBits(HTDC[0]);
        } else {
          pos = 32767 + Diff;
          writeBits(HTDC[category[pos]]);
          writeBits(bitcode[pos]);
        }
        var end0pos = 63;
        for (; end0pos > 0 && DU[end0pos] == 0; end0pos--) {
        }
        ;
        if (end0pos == 0) {
          writeBits(EOB);
          return DC;
        }
        var i = 1;
        var lng;
        while (i <= end0pos) {
          var startpos = i;
          for (; DU[i] == 0 && i <= end0pos; ++i) {
          }
          var nrzeroes = i - startpos;
          if (nrzeroes >= I16) {
            lng = nrzeroes >> 4;
            for (var nrmarker = 1; nrmarker <= lng; ++nrmarker)
              writeBits(M16zeroes);
            nrzeroes = nrzeroes & 15;
          }
          pos = 32767 + DU[i];
          writeBits(HTAC[(nrzeroes << 4) + category[pos]]);
          writeBits(bitcode[pos]);
          i++;
        }
        if (end0pos != I63) {
          writeBits(EOB);
        }
        return DC;
      }
      function initCharLookupTable() {
        var sfcc = String.fromCharCode;
        for (var i = 0; i < 256; i++) {
          clt[i] = sfcc(i);
        }
      }
      this.encode = function(image, quality2) {
        var time_start = (/* @__PURE__ */ new Date()).getTime();
        if (quality2) setQuality(quality2);
        byteout = new Array();
        bytenew = 0;
        bytepos = 7;
        writeWord(65496);
        writeAPP0();
        writeCOM(image.comments);
        writeAPP1(image.exifBuffer);
        writeDQT();
        writeSOF0(image.width, image.height);
        writeDHT();
        writeSOS();
        var DCY = 0;
        var DCU = 0;
        var DCV = 0;
        bytenew = 0;
        bytepos = 7;
        this.encode.displayName = "_encode_";
        var imageData = image.data;
        var width = image.width;
        var height = image.height;
        var quadWidth = width * 4;
        var tripleWidth = width * 3;
        var x, y = 0;
        var r, g, b;
        var start, p, col, row, pos;
        while (y < height) {
          x = 0;
          while (x < quadWidth) {
            start = quadWidth * y + x;
            p = start;
            col = -1;
            row = 0;
            for (pos = 0; pos < 64; pos++) {
              row = pos >> 3;
              col = (pos & 7) * 4;
              p = start + row * quadWidth + col;
              if (y + row >= height) {
                p -= quadWidth * (y + 1 + row - height);
              }
              if (x + col >= quadWidth) {
                p -= x + col - quadWidth + 4;
              }
              r = imageData[p++];
              g = imageData[p++];
              b = imageData[p++];
              YDU[pos] = (RGB_YUV_TABLE[r] + RGB_YUV_TABLE[g + 256 >> 0] + RGB_YUV_TABLE[b + 512 >> 0] >> 16) - 128;
              UDU[pos] = (RGB_YUV_TABLE[r + 768 >> 0] + RGB_YUV_TABLE[g + 1024 >> 0] + RGB_YUV_TABLE[b + 1280 >> 0] >> 16) - 128;
              VDU[pos] = (RGB_YUV_TABLE[r + 1280 >> 0] + RGB_YUV_TABLE[g + 1536 >> 0] + RGB_YUV_TABLE[b + 1792 >> 0] >> 16) - 128;
            }
            DCY = processDU(YDU, fdtbl_Y, DCY, YDC_HT, YAC_HT);
            DCU = processDU(UDU, fdtbl_UV, DCU, UVDC_HT, UVAC_HT);
            DCV = processDU(VDU, fdtbl_UV, DCV, UVDC_HT, UVAC_HT);
            x += 32;
          }
          y += 8;
        }
        if (bytepos >= 0) {
          var fillbits = [];
          fillbits[1] = bytepos + 1;
          fillbits[0] = (1 << bytepos + 1) - 1;
          writeBits(fillbits);
        }
        writeWord(65497);
        if (typeof module2 === "undefined") return new Uint8Array(byteout);
        return Buffer.from(byteout);
        var jpegDataUri = "data:image/jpeg;base64," + btoa(byteout.join(""));
        byteout = [];
        var duration = (/* @__PURE__ */ new Date()).getTime() - time_start;
        return jpegDataUri;
      };
      function setQuality(quality2) {
        if (quality2 <= 0) {
          quality2 = 1;
        }
        if (quality2 > 100) {
          quality2 = 100;
        }
        if (currentQuality == quality2) return;
        var sf = 0;
        if (quality2 < 50) {
          sf = Math.floor(5e3 / quality2);
        } else {
          sf = Math.floor(200 - quality2 * 2);
        }
        initQuantTables(sf);
        currentQuality = quality2;
      }
      function init() {
        var time_start = (/* @__PURE__ */ new Date()).getTime();
        if (!quality) quality = 50;
        initCharLookupTable();
        initHuffmanTbl();
        initCategoryNumber();
        initRGBYUVTable();
        setQuality(quality);
        var duration = (/* @__PURE__ */ new Date()).getTime() - time_start;
      }
      init();
    }
    if (typeof module2 !== "undefined") {
      module2.exports = encode;
    } else if (typeof window !== "undefined") {
      window["jpeg-js"] = window["jpeg-js"] || {};
      window["jpeg-js"].encode = encode;
    }
    function encode(imgData, qu) {
      if (typeof qu === "undefined") qu = 50;
      var encoder = new JPEGEncoder(qu);
      var data = encoder.encode(imgData, qu);
      return {
        data,
        width: imgData.width,
        height: imgData.height
      };
    }
  }
});

// node_modules/jpeg-js/lib/decoder.js
var require_decoder = __commonJS({
  "node_modules/jpeg-js/lib/decoder.js"(exports2, module2) {
    var JpegImage = (function jpegImage() {
      "use strict";
      var dctZigZag = new Int32Array([
        0,
        1,
        8,
        16,
        9,
        2,
        3,
        10,
        17,
        24,
        32,
        25,
        18,
        11,
        4,
        5,
        12,
        19,
        26,
        33,
        40,
        48,
        41,
        34,
        27,
        20,
        13,
        6,
        7,
        14,
        21,
        28,
        35,
        42,
        49,
        56,
        57,
        50,
        43,
        36,
        29,
        22,
        15,
        23,
        30,
        37,
        44,
        51,
        58,
        59,
        52,
        45,
        38,
        31,
        39,
        46,
        53,
        60,
        61,
        54,
        47,
        55,
        62,
        63
      ]);
      var dctCos1 = 4017;
      var dctSin1 = 799;
      var dctCos3 = 3406;
      var dctSin3 = 2276;
      var dctCos6 = 1567;
      var dctSin6 = 3784;
      var dctSqrt2 = 5793;
      var dctSqrt1d2 = 2896;
      function constructor() {
      }
      function buildHuffmanTable(codeLengths, values) {
        var k = 0, code = [], i, j, length = 16;
        while (length > 0 && !codeLengths[length - 1])
          length--;
        code.push({ children: [], index: 0 });
        var p = code[0], q;
        for (i = 0; i < length; i++) {
          for (j = 0; j < codeLengths[i]; j++) {
            p = code.pop();
            p.children[p.index] = values[k];
            while (p.index > 0) {
              if (code.length === 0)
                throw new Error("Could not recreate Huffman Table");
              p = code.pop();
            }
            p.index++;
            code.push(p);
            while (code.length <= i) {
              code.push(q = { children: [], index: 0 });
              p.children[p.index] = q.children;
              p = q;
            }
            k++;
          }
          if (i + 1 < length) {
            code.push(q = { children: [], index: 0 });
            p.children[p.index] = q.children;
            p = q;
          }
        }
        return code[0].children;
      }
      function decodeScan(data, offset, frame, components, resetInterval, spectralStart, spectralEnd, successivePrev, successive, opts) {
        var precision = frame.precision;
        var samplesPerLine = frame.samplesPerLine;
        var scanLines = frame.scanLines;
        var mcusPerLine = frame.mcusPerLine;
        var progressive = frame.progressive;
        var maxH = frame.maxH, maxV = frame.maxV;
        var startOffset = offset, bitsData = 0, bitsCount = 0;
        function readBit() {
          if (bitsCount > 0) {
            bitsCount--;
            return bitsData >> bitsCount & 1;
          }
          bitsData = data[offset++];
          if (bitsData == 255) {
            var nextByte = data[offset++];
            if (nextByte) {
              throw new Error("unexpected marker: " + (bitsData << 8 | nextByte).toString(16));
            }
          }
          bitsCount = 7;
          return bitsData >>> 7;
        }
        function decodeHuffman(tree) {
          var node = tree, bit;
          while ((bit = readBit()) !== null) {
            node = node[bit];
            if (typeof node === "number")
              return node;
            if (typeof node !== "object")
              throw new Error("invalid huffman sequence");
          }
          return null;
        }
        function receive(length) {
          var n2 = 0;
          while (length > 0) {
            var bit = readBit();
            if (bit === null) return;
            n2 = n2 << 1 | bit;
            length--;
          }
          return n2;
        }
        function receiveAndExtend(length) {
          var n2 = receive(length);
          if (n2 >= 1 << length - 1)
            return n2;
          return n2 + (-1 << length) + 1;
        }
        function decodeBaseline(component2, zz) {
          var t = decodeHuffman(component2.huffmanTableDC);
          var diff = t === 0 ? 0 : receiveAndExtend(t);
          zz[0] = component2.pred += diff;
          var k2 = 1;
          while (k2 < 64) {
            var rs = decodeHuffman(component2.huffmanTableAC);
            var s = rs & 15, r = rs >> 4;
            if (s === 0) {
              if (r < 15)
                break;
              k2 += 16;
              continue;
            }
            k2 += r;
            var z = dctZigZag[k2];
            zz[z] = receiveAndExtend(s);
            k2++;
          }
        }
        function decodeDCFirst(component2, zz) {
          var t = decodeHuffman(component2.huffmanTableDC);
          var diff = t === 0 ? 0 : receiveAndExtend(t) << successive;
          zz[0] = component2.pred += diff;
        }
        function decodeDCSuccessive(component2, zz) {
          zz[0] |= readBit() << successive;
        }
        var eobrun = 0;
        function decodeACFirst(component2, zz) {
          if (eobrun > 0) {
            eobrun--;
            return;
          }
          var k2 = spectralStart, e = spectralEnd;
          while (k2 <= e) {
            var rs = decodeHuffman(component2.huffmanTableAC);
            var s = rs & 15, r = rs >> 4;
            if (s === 0) {
              if (r < 15) {
                eobrun = receive(r) + (1 << r) - 1;
                break;
              }
              k2 += 16;
              continue;
            }
            k2 += r;
            var z = dctZigZag[k2];
            zz[z] = receiveAndExtend(s) * (1 << successive);
            k2++;
          }
        }
        var successiveACState = 0, successiveACNextValue;
        function decodeACSuccessive(component2, zz) {
          var k2 = spectralStart, e = spectralEnd, r = 0;
          while (k2 <= e) {
            var z = dctZigZag[k2];
            var direction = zz[z] < 0 ? -1 : 1;
            switch (successiveACState) {
              case 0:
                var rs = decodeHuffman(component2.huffmanTableAC);
                var s = rs & 15, r = rs >> 4;
                if (s === 0) {
                  if (r < 15) {
                    eobrun = receive(r) + (1 << r);
                    successiveACState = 4;
                  } else {
                    r = 16;
                    successiveACState = 1;
                  }
                } else {
                  if (s !== 1)
                    throw new Error("invalid ACn encoding");
                  successiveACNextValue = receiveAndExtend(s);
                  successiveACState = r ? 2 : 3;
                }
                continue;
              case 1:
              // skipping r zero items
              case 2:
                if (zz[z])
                  zz[z] += (readBit() << successive) * direction;
                else {
                  r--;
                  if (r === 0)
                    successiveACState = successiveACState == 2 ? 3 : 0;
                }
                break;
              case 3:
                if (zz[z])
                  zz[z] += (readBit() << successive) * direction;
                else {
                  zz[z] = successiveACNextValue << successive;
                  successiveACState = 0;
                }
                break;
              case 4:
                if (zz[z])
                  zz[z] += (readBit() << successive) * direction;
                break;
            }
            k2++;
          }
          if (successiveACState === 4) {
            eobrun--;
            if (eobrun === 0)
              successiveACState = 0;
          }
        }
        function decodeMcu(component2, decode2, mcu2, row, col) {
          var mcuRow = mcu2 / mcusPerLine | 0;
          var mcuCol = mcu2 % mcusPerLine;
          var blockRow = mcuRow * component2.v + row;
          var blockCol = mcuCol * component2.h + col;
          if (component2.blocks[blockRow] === void 0 && opts.tolerantDecoding)
            return;
          decode2(component2, component2.blocks[blockRow][blockCol]);
        }
        function decodeBlock(component2, decode2, mcu2) {
          var blockRow = mcu2 / component2.blocksPerLine | 0;
          var blockCol = mcu2 % component2.blocksPerLine;
          if (component2.blocks[blockRow] === void 0 && opts.tolerantDecoding)
            return;
          decode2(component2, component2.blocks[blockRow][blockCol]);
        }
        var componentsLength = components.length;
        var component, i, j, k, n;
        var decodeFn;
        if (progressive) {
          if (spectralStart === 0)
            decodeFn = successivePrev === 0 ? decodeDCFirst : decodeDCSuccessive;
          else
            decodeFn = successivePrev === 0 ? decodeACFirst : decodeACSuccessive;
        } else {
          decodeFn = decodeBaseline;
        }
        var mcu = 0, marker;
        var mcuExpected;
        if (componentsLength == 1) {
          mcuExpected = components[0].blocksPerLine * components[0].blocksPerColumn;
        } else {
          mcuExpected = mcusPerLine * frame.mcusPerColumn;
        }
        if (!resetInterval) resetInterval = mcuExpected;
        var h, v;
        while (mcu < mcuExpected) {
          for (i = 0; i < componentsLength; i++)
            components[i].pred = 0;
          eobrun = 0;
          if (componentsLength == 1) {
            component = components[0];
            for (n = 0; n < resetInterval; n++) {
              decodeBlock(component, decodeFn, mcu);
              mcu++;
            }
          } else {
            for (n = 0; n < resetInterval; n++) {
              for (i = 0; i < componentsLength; i++) {
                component = components[i];
                h = component.h;
                v = component.v;
                for (j = 0; j < v; j++) {
                  for (k = 0; k < h; k++) {
                    decodeMcu(component, decodeFn, mcu, j, k);
                  }
                }
              }
              mcu++;
              if (mcu === mcuExpected) break;
            }
          }
          if (mcu === mcuExpected) {
            do {
              if (data[offset] === 255) {
                if (data[offset + 1] !== 0) {
                  break;
                }
              }
              offset += 1;
            } while (offset < data.length - 2);
          }
          bitsCount = 0;
          marker = data[offset] << 8 | data[offset + 1];
          if (marker < 65280) {
            throw new Error("marker was not found");
          }
          if (marker >= 65488 && marker <= 65495) {
            offset += 2;
          } else
            break;
        }
        return offset - startOffset;
      }
      function buildComponentData(frame, component) {
        var lines = [];
        var blocksPerLine = component.blocksPerLine;
        var blocksPerColumn = component.blocksPerColumn;
        var samplesPerLine = blocksPerLine << 3;
        var R = new Int32Array(64), r = new Uint8Array(64);
        function quantizeAndInverse(zz, dataOut, dataIn) {
          var qt = component.quantizationTable;
          var v0, v1, v2, v3, v4, v5, v6, v7, t;
          var p = dataIn;
          var i2;
          for (i2 = 0; i2 < 64; i2++)
            p[i2] = zz[i2] * qt[i2];
          for (i2 = 0; i2 < 8; ++i2) {
            var row = 8 * i2;
            if (p[1 + row] == 0 && p[2 + row] == 0 && p[3 + row] == 0 && p[4 + row] == 0 && p[5 + row] == 0 && p[6 + row] == 0 && p[7 + row] == 0) {
              t = dctSqrt2 * p[0 + row] + 512 >> 10;
              p[0 + row] = t;
              p[1 + row] = t;
              p[2 + row] = t;
              p[3 + row] = t;
              p[4 + row] = t;
              p[5 + row] = t;
              p[6 + row] = t;
              p[7 + row] = t;
              continue;
            }
            v0 = dctSqrt2 * p[0 + row] + 128 >> 8;
            v1 = dctSqrt2 * p[4 + row] + 128 >> 8;
            v2 = p[2 + row];
            v3 = p[6 + row];
            v4 = dctSqrt1d2 * (p[1 + row] - p[7 + row]) + 128 >> 8;
            v7 = dctSqrt1d2 * (p[1 + row] + p[7 + row]) + 128 >> 8;
            v5 = p[3 + row] << 4;
            v6 = p[5 + row] << 4;
            t = v0 - v1 + 1 >> 1;
            v0 = v0 + v1 + 1 >> 1;
            v1 = t;
            t = v2 * dctSin6 + v3 * dctCos6 + 128 >> 8;
            v2 = v2 * dctCos6 - v3 * dctSin6 + 128 >> 8;
            v3 = t;
            t = v4 - v6 + 1 >> 1;
            v4 = v4 + v6 + 1 >> 1;
            v6 = t;
            t = v7 + v5 + 1 >> 1;
            v5 = v7 - v5 + 1 >> 1;
            v7 = t;
            t = v0 - v3 + 1 >> 1;
            v0 = v0 + v3 + 1 >> 1;
            v3 = t;
            t = v1 - v2 + 1 >> 1;
            v1 = v1 + v2 + 1 >> 1;
            v2 = t;
            t = v4 * dctSin3 + v7 * dctCos3 + 2048 >> 12;
            v4 = v4 * dctCos3 - v7 * dctSin3 + 2048 >> 12;
            v7 = t;
            t = v5 * dctSin1 + v6 * dctCos1 + 2048 >> 12;
            v5 = v5 * dctCos1 - v6 * dctSin1 + 2048 >> 12;
            v6 = t;
            p[0 + row] = v0 + v7;
            p[7 + row] = v0 - v7;
            p[1 + row] = v1 + v6;
            p[6 + row] = v1 - v6;
            p[2 + row] = v2 + v5;
            p[5 + row] = v2 - v5;
            p[3 + row] = v3 + v4;
            p[4 + row] = v3 - v4;
          }
          for (i2 = 0; i2 < 8; ++i2) {
            var col = i2;
            if (p[1 * 8 + col] == 0 && p[2 * 8 + col] == 0 && p[3 * 8 + col] == 0 && p[4 * 8 + col] == 0 && p[5 * 8 + col] == 0 && p[6 * 8 + col] == 0 && p[7 * 8 + col] == 0) {
              t = dctSqrt2 * dataIn[i2 + 0] + 8192 >> 14;
              p[0 * 8 + col] = t;
              p[1 * 8 + col] = t;
              p[2 * 8 + col] = t;
              p[3 * 8 + col] = t;
              p[4 * 8 + col] = t;
              p[5 * 8 + col] = t;
              p[6 * 8 + col] = t;
              p[7 * 8 + col] = t;
              continue;
            }
            v0 = dctSqrt2 * p[0 * 8 + col] + 2048 >> 12;
            v1 = dctSqrt2 * p[4 * 8 + col] + 2048 >> 12;
            v2 = p[2 * 8 + col];
            v3 = p[6 * 8 + col];
            v4 = dctSqrt1d2 * (p[1 * 8 + col] - p[7 * 8 + col]) + 2048 >> 12;
            v7 = dctSqrt1d2 * (p[1 * 8 + col] + p[7 * 8 + col]) + 2048 >> 12;
            v5 = p[3 * 8 + col];
            v6 = p[5 * 8 + col];
            t = v0 - v1 + 1 >> 1;
            v0 = v0 + v1 + 1 >> 1;
            v1 = t;
            t = v2 * dctSin6 + v3 * dctCos6 + 2048 >> 12;
            v2 = v2 * dctCos6 - v3 * dctSin6 + 2048 >> 12;
            v3 = t;
            t = v4 - v6 + 1 >> 1;
            v4 = v4 + v6 + 1 >> 1;
            v6 = t;
            t = v7 + v5 + 1 >> 1;
            v5 = v7 - v5 + 1 >> 1;
            v7 = t;
            t = v0 - v3 + 1 >> 1;
            v0 = v0 + v3 + 1 >> 1;
            v3 = t;
            t = v1 - v2 + 1 >> 1;
            v1 = v1 + v2 + 1 >> 1;
            v2 = t;
            t = v4 * dctSin3 + v7 * dctCos3 + 2048 >> 12;
            v4 = v4 * dctCos3 - v7 * dctSin3 + 2048 >> 12;
            v7 = t;
            t = v5 * dctSin1 + v6 * dctCos1 + 2048 >> 12;
            v5 = v5 * dctCos1 - v6 * dctSin1 + 2048 >> 12;
            v6 = t;
            p[0 * 8 + col] = v0 + v7;
            p[7 * 8 + col] = v0 - v7;
            p[1 * 8 + col] = v1 + v6;
            p[6 * 8 + col] = v1 - v6;
            p[2 * 8 + col] = v2 + v5;
            p[5 * 8 + col] = v2 - v5;
            p[3 * 8 + col] = v3 + v4;
            p[4 * 8 + col] = v3 - v4;
          }
          for (i2 = 0; i2 < 64; ++i2) {
            var sample2 = 128 + (p[i2] + 8 >> 4);
            dataOut[i2] = sample2 < 0 ? 0 : sample2 > 255 ? 255 : sample2;
          }
        }
        requestMemoryAllocation(samplesPerLine * blocksPerColumn * 8);
        var i, j;
        for (var blockRow = 0; blockRow < blocksPerColumn; blockRow++) {
          var scanLine = blockRow << 3;
          for (i = 0; i < 8; i++)
            lines.push(new Uint8Array(samplesPerLine));
          for (var blockCol = 0; blockCol < blocksPerLine; blockCol++) {
            quantizeAndInverse(component.blocks[blockRow][blockCol], r, R);
            var offset = 0, sample = blockCol << 3;
            for (j = 0; j < 8; j++) {
              var line = lines[scanLine + j];
              for (i = 0; i < 8; i++)
                line[sample + i] = r[offset++];
            }
          }
        }
        return lines;
      }
      function clampTo8bit(a) {
        return a < 0 ? 0 : a > 255 ? 255 : a;
      }
      constructor.prototype = {
        load: function load(path2) {
          var xhr = new XMLHttpRequest();
          xhr.open("GET", path2, true);
          xhr.responseType = "arraybuffer";
          xhr.onload = (function() {
            var data = new Uint8Array(xhr.response || xhr.mozResponseArrayBuffer);
            this.parse(data);
            if (this.onload)
              this.onload();
          }).bind(this);
          xhr.send(null);
        },
        parse: function parse(data) {
          var maxResolutionInPixels = this.opts.maxResolutionInMP * 1e3 * 1e3;
          var offset = 0, length = data.length;
          function readUint16() {
            var value = data[offset] << 8 | data[offset + 1];
            offset += 2;
            return value;
          }
          function readDataBlock() {
            var length2 = readUint16();
            var array = data.subarray(offset, offset + length2 - 2);
            offset += array.length;
            return array;
          }
          function prepareComponents(frame2) {
            var maxH2 = 1, maxV2 = 1;
            var component2, componentId2;
            for (componentId2 in frame2.components) {
              if (frame2.components.hasOwnProperty(componentId2)) {
                component2 = frame2.components[componentId2];
                if (maxH2 < component2.h) maxH2 = component2.h;
                if (maxV2 < component2.v) maxV2 = component2.v;
              }
            }
            var mcusPerLine = Math.ceil(frame2.samplesPerLine / 8 / maxH2);
            var mcusPerColumn = Math.ceil(frame2.scanLines / 8 / maxV2);
            for (componentId2 in frame2.components) {
              if (frame2.components.hasOwnProperty(componentId2)) {
                component2 = frame2.components[componentId2];
                var blocksPerLine = Math.ceil(Math.ceil(frame2.samplesPerLine / 8) * component2.h / maxH2);
                var blocksPerColumn = Math.ceil(Math.ceil(frame2.scanLines / 8) * component2.v / maxV2);
                var blocksPerLineForMcu = mcusPerLine * component2.h;
                var blocksPerColumnForMcu = mcusPerColumn * component2.v;
                var blocksToAllocate = blocksPerColumnForMcu * blocksPerLineForMcu;
                var blocks = [];
                requestMemoryAllocation(blocksToAllocate * 256);
                for (var i2 = 0; i2 < blocksPerColumnForMcu; i2++) {
                  var row = [];
                  for (var j2 = 0; j2 < blocksPerLineForMcu; j2++)
                    row.push(new Int32Array(64));
                  blocks.push(row);
                }
                component2.blocksPerLine = blocksPerLine;
                component2.blocksPerColumn = blocksPerColumn;
                component2.blocks = blocks;
              }
            }
            frame2.maxH = maxH2;
            frame2.maxV = maxV2;
            frame2.mcusPerLine = mcusPerLine;
            frame2.mcusPerColumn = mcusPerColumn;
          }
          var jfif = null;
          var adobe = null;
          var pixels = null;
          var frame, resetInterval;
          var quantizationTables = [], frames = [];
          var huffmanTablesAC = [], huffmanTablesDC = [];
          var fileMarker = readUint16();
          var malformedDataOffset = -1;
          this.comments = [];
          if (fileMarker != 65496) {
            throw new Error("SOI not found");
          }
          fileMarker = readUint16();
          while (fileMarker != 65497) {
            var i, j, l;
            switch (fileMarker) {
              case 65280:
                break;
              case 65504:
              // APP0 (Application Specific)
              case 65505:
              // APP1
              case 65506:
              // APP2
              case 65507:
              // APP3
              case 65508:
              // APP4
              case 65509:
              // APP5
              case 65510:
              // APP6
              case 65511:
              // APP7
              case 65512:
              // APP8
              case 65513:
              // APP9
              case 65514:
              // APP10
              case 65515:
              // APP11
              case 65516:
              // APP12
              case 65517:
              // APP13
              case 65518:
              // APP14
              case 65519:
              // APP15
              case 65534:
                var appData = readDataBlock();
                if (fileMarker === 65534) {
                  var comment = String.fromCharCode.apply(null, appData);
                  this.comments.push(comment);
                }
                if (fileMarker === 65504) {
                  if (appData[0] === 74 && appData[1] === 70 && appData[2] === 73 && appData[3] === 70 && appData[4] === 0) {
                    jfif = {
                      version: { major: appData[5], minor: appData[6] },
                      densityUnits: appData[7],
                      xDensity: appData[8] << 8 | appData[9],
                      yDensity: appData[10] << 8 | appData[11],
                      thumbWidth: appData[12],
                      thumbHeight: appData[13],
                      thumbData: appData.subarray(14, 14 + 3 * appData[12] * appData[13])
                    };
                  }
                }
                if (fileMarker === 65505) {
                  if (appData[0] === 69 && appData[1] === 120 && appData[2] === 105 && appData[3] === 102 && appData[4] === 0) {
                    this.exifBuffer = appData.subarray(5, appData.length);
                  }
                }
                if (fileMarker === 65518) {
                  if (appData[0] === 65 && appData[1] === 100 && appData[2] === 111 && appData[3] === 98 && appData[4] === 101 && appData[5] === 0) {
                    adobe = {
                      version: appData[6],
                      flags0: appData[7] << 8 | appData[8],
                      flags1: appData[9] << 8 | appData[10],
                      transformCode: appData[11]
                    };
                  }
                }
                break;
              case 65499:
                var quantizationTablesLength = readUint16();
                var quantizationTablesEnd = quantizationTablesLength + offset - 2;
                while (offset < quantizationTablesEnd) {
                  var quantizationTableSpec = data[offset++];
                  requestMemoryAllocation(64 * 4);
                  var tableData = new Int32Array(64);
                  if (quantizationTableSpec >> 4 === 0) {
                    for (j = 0; j < 64; j++) {
                      var z = dctZigZag[j];
                      tableData[z] = data[offset++];
                    }
                  } else if (quantizationTableSpec >> 4 === 1) {
                    for (j = 0; j < 64; j++) {
                      var z = dctZigZag[j];
                      tableData[z] = readUint16();
                    }
                  } else
                    throw new Error("DQT: invalid table spec");
                  quantizationTables[quantizationTableSpec & 15] = tableData;
                }
                break;
              case 65472:
              // SOF0 (Start of Frame, Baseline DCT)
              case 65473:
              // SOF1 (Start of Frame, Extended DCT)
              case 65474:
                readUint16();
                frame = {};
                frame.extended = fileMarker === 65473;
                frame.progressive = fileMarker === 65474;
                frame.precision = data[offset++];
                frame.scanLines = readUint16();
                frame.samplesPerLine = readUint16();
                frame.components = {};
                frame.componentsOrder = [];
                var pixelsInFrame = frame.scanLines * frame.samplesPerLine;
                if (pixelsInFrame > maxResolutionInPixels) {
                  var exceededAmount = Math.ceil((pixelsInFrame - maxResolutionInPixels) / 1e6);
                  throw new Error(`maxResolutionInMP limit exceeded by ${exceededAmount}MP`);
                }
                var componentsCount = data[offset++], componentId;
                var maxH = 0, maxV = 0;
                for (i = 0; i < componentsCount; i++) {
                  componentId = data[offset];
                  var h = data[offset + 1] >> 4;
                  var v = data[offset + 1] & 15;
                  var qId = data[offset + 2];
                  if (h <= 0 || v <= 0) {
                    throw new Error("Invalid sampling factor, expected values above 0");
                  }
                  frame.componentsOrder.push(componentId);
                  frame.components[componentId] = {
                    h,
                    v,
                    quantizationIdx: qId
                  };
                  offset += 3;
                }
                prepareComponents(frame);
                frames.push(frame);
                break;
              case 65476:
                var huffmanLength = readUint16();
                for (i = 2; i < huffmanLength; ) {
                  var huffmanTableSpec = data[offset++];
                  var codeLengths = new Uint8Array(16);
                  var codeLengthSum = 0;
                  for (j = 0; j < 16; j++, offset++) {
                    codeLengthSum += codeLengths[j] = data[offset];
                  }
                  requestMemoryAllocation(16 + codeLengthSum);
                  var huffmanValues = new Uint8Array(codeLengthSum);
                  for (j = 0; j < codeLengthSum; j++, offset++)
                    huffmanValues[j] = data[offset];
                  i += 17 + codeLengthSum;
                  (huffmanTableSpec >> 4 === 0 ? huffmanTablesDC : huffmanTablesAC)[huffmanTableSpec & 15] = buildHuffmanTable(codeLengths, huffmanValues);
                }
                break;
              case 65501:
                readUint16();
                resetInterval = readUint16();
                break;
              case 65500:
                readUint16();
                readUint16();
                break;
              case 65498:
                var scanLength = readUint16();
                var selectorsCount = data[offset++];
                var components = [], component;
                for (i = 0; i < selectorsCount; i++) {
                  component = frame.components[data[offset++]];
                  var tableSpec = data[offset++];
                  component.huffmanTableDC = huffmanTablesDC[tableSpec >> 4];
                  component.huffmanTableAC = huffmanTablesAC[tableSpec & 15];
                  components.push(component);
                }
                var spectralStart = data[offset++];
                var spectralEnd = data[offset++];
                var successiveApproximation = data[offset++];
                var processed = decodeScan(
                  data,
                  offset,
                  frame,
                  components,
                  resetInterval,
                  spectralStart,
                  spectralEnd,
                  successiveApproximation >> 4,
                  successiveApproximation & 15,
                  this.opts
                );
                offset += processed;
                break;
              case 65535:
                if (data[offset] !== 255) {
                  offset--;
                }
                break;
              default:
                if (data[offset - 3] == 255 && data[offset - 2] >= 192 && data[offset - 2] <= 254) {
                  offset -= 3;
                  break;
                } else if (fileMarker === 224 || fileMarker == 225) {
                  if (malformedDataOffset !== -1) {
                    throw new Error(`first unknown JPEG marker at offset ${malformedDataOffset.toString(16)}, second unknown JPEG marker ${fileMarker.toString(16)} at offset ${(offset - 1).toString(16)}`);
                  }
                  malformedDataOffset = offset - 1;
                  const nextOffset = readUint16();
                  if (data[offset + nextOffset - 2] === 255) {
                    offset += nextOffset - 2;
                    break;
                  }
                }
                throw new Error("unknown JPEG marker " + fileMarker.toString(16));
            }
            fileMarker = readUint16();
          }
          if (frames.length != 1)
            throw new Error("only single frame JPEGs supported");
          for (var i = 0; i < frames.length; i++) {
            var cp = frames[i].components;
            for (var j in cp) {
              cp[j].quantizationTable = quantizationTables[cp[j].quantizationIdx];
              delete cp[j].quantizationIdx;
            }
          }
          this.width = frame.samplesPerLine;
          this.height = frame.scanLines;
          this.jfif = jfif;
          this.adobe = adobe;
          this.components = [];
          for (var i = 0; i < frame.componentsOrder.length; i++) {
            var component = frame.components[frame.componentsOrder[i]];
            this.components.push({
              lines: buildComponentData(frame, component),
              scaleX: component.h / frame.maxH,
              scaleY: component.v / frame.maxV
            });
          }
        },
        getData: function getData(width, height) {
          var scaleX = this.width / width, scaleY = this.height / height;
          var component1, component2, component3, component4;
          var component1Line, component2Line, component3Line, component4Line;
          var x, y;
          var offset = 0;
          var Y, Cb, Cr, K, C, M, Ye, R, G, B;
          var colorTransform;
          var dataLength = width * height * this.components.length;
          requestMemoryAllocation(dataLength);
          var data = new Uint8Array(dataLength);
          switch (this.components.length) {
            case 1:
              component1 = this.components[0];
              for (y = 0; y < height; y++) {
                component1Line = component1.lines[0 | y * component1.scaleY * scaleY];
                for (x = 0; x < width; x++) {
                  Y = component1Line[0 | x * component1.scaleX * scaleX];
                  data[offset++] = Y;
                }
              }
              break;
            case 2:
              component1 = this.components[0];
              component2 = this.components[1];
              for (y = 0; y < height; y++) {
                component1Line = component1.lines[0 | y * component1.scaleY * scaleY];
                component2Line = component2.lines[0 | y * component2.scaleY * scaleY];
                for (x = 0; x < width; x++) {
                  Y = component1Line[0 | x * component1.scaleX * scaleX];
                  data[offset++] = Y;
                  Y = component2Line[0 | x * component2.scaleX * scaleX];
                  data[offset++] = Y;
                }
              }
              break;
            case 3:
              colorTransform = true;
              if (this.adobe && this.adobe.transformCode)
                colorTransform = true;
              else if (typeof this.opts.colorTransform !== "undefined")
                colorTransform = !!this.opts.colorTransform;
              component1 = this.components[0];
              component2 = this.components[1];
              component3 = this.components[2];
              for (y = 0; y < height; y++) {
                component1Line = component1.lines[0 | y * component1.scaleY * scaleY];
                component2Line = component2.lines[0 | y * component2.scaleY * scaleY];
                component3Line = component3.lines[0 | y * component3.scaleY * scaleY];
                for (x = 0; x < width; x++) {
                  if (!colorTransform) {
                    R = component1Line[0 | x * component1.scaleX * scaleX];
                    G = component2Line[0 | x * component2.scaleX * scaleX];
                    B = component3Line[0 | x * component3.scaleX * scaleX];
                  } else {
                    Y = component1Line[0 | x * component1.scaleX * scaleX];
                    Cb = component2Line[0 | x * component2.scaleX * scaleX];
                    Cr = component3Line[0 | x * component3.scaleX * scaleX];
                    R = clampTo8bit(Y + 1.402 * (Cr - 128));
                    G = clampTo8bit(Y - 0.3441363 * (Cb - 128) - 0.71413636 * (Cr - 128));
                    B = clampTo8bit(Y + 1.772 * (Cb - 128));
                  }
                  data[offset++] = R;
                  data[offset++] = G;
                  data[offset++] = B;
                }
              }
              break;
            case 4:
              if (!this.adobe)
                throw new Error("Unsupported color mode (4 components)");
              colorTransform = false;
              if (this.adobe && this.adobe.transformCode)
                colorTransform = true;
              else if (typeof this.opts.colorTransform !== "undefined")
                colorTransform = !!this.opts.colorTransform;
              component1 = this.components[0];
              component2 = this.components[1];
              component3 = this.components[2];
              component4 = this.components[3];
              for (y = 0; y < height; y++) {
                component1Line = component1.lines[0 | y * component1.scaleY * scaleY];
                component2Line = component2.lines[0 | y * component2.scaleY * scaleY];
                component3Line = component3.lines[0 | y * component3.scaleY * scaleY];
                component4Line = component4.lines[0 | y * component4.scaleY * scaleY];
                for (x = 0; x < width; x++) {
                  if (!colorTransform) {
                    C = component1Line[0 | x * component1.scaleX * scaleX];
                    M = component2Line[0 | x * component2.scaleX * scaleX];
                    Ye = component3Line[0 | x * component3.scaleX * scaleX];
                    K = component4Line[0 | x * component4.scaleX * scaleX];
                  } else {
                    Y = component1Line[0 | x * component1.scaleX * scaleX];
                    Cb = component2Line[0 | x * component2.scaleX * scaleX];
                    Cr = component3Line[0 | x * component3.scaleX * scaleX];
                    K = component4Line[0 | x * component4.scaleX * scaleX];
                    C = 255 - clampTo8bit(Y + 1.402 * (Cr - 128));
                    M = 255 - clampTo8bit(Y - 0.3441363 * (Cb - 128) - 0.71413636 * (Cr - 128));
                    Ye = 255 - clampTo8bit(Y + 1.772 * (Cb - 128));
                  }
                  data[offset++] = 255 - C;
                  data[offset++] = 255 - M;
                  data[offset++] = 255 - Ye;
                  data[offset++] = 255 - K;
                }
              }
              break;
            default:
              throw new Error("Unsupported color mode");
          }
          return data;
        },
        copyToImageData: function copyToImageData(imageData, formatAsRGBA) {
          var width = imageData.width, height = imageData.height;
          var imageDataArray = imageData.data;
          var data = this.getData(width, height);
          var i = 0, j = 0, x, y;
          var Y, K, C, M, R, G, B;
          switch (this.components.length) {
            case 1:
              for (y = 0; y < height; y++) {
                for (x = 0; x < width; x++) {
                  Y = data[i++];
                  imageDataArray[j++] = Y;
                  imageDataArray[j++] = Y;
                  imageDataArray[j++] = Y;
                  if (formatAsRGBA) {
                    imageDataArray[j++] = 255;
                  }
                }
              }
              break;
            case 3:
              for (y = 0; y < height; y++) {
                for (x = 0; x < width; x++) {
                  R = data[i++];
                  G = data[i++];
                  B = data[i++];
                  imageDataArray[j++] = R;
                  imageDataArray[j++] = G;
                  imageDataArray[j++] = B;
                  if (formatAsRGBA) {
                    imageDataArray[j++] = 255;
                  }
                }
              }
              break;
            case 4:
              for (y = 0; y < height; y++) {
                for (x = 0; x < width; x++) {
                  C = data[i++];
                  M = data[i++];
                  Y = data[i++];
                  K = data[i++];
                  R = 255 - clampTo8bit(C * (1 - K / 255) + K);
                  G = 255 - clampTo8bit(M * (1 - K / 255) + K);
                  B = 255 - clampTo8bit(Y * (1 - K / 255) + K);
                  imageDataArray[j++] = R;
                  imageDataArray[j++] = G;
                  imageDataArray[j++] = B;
                  if (formatAsRGBA) {
                    imageDataArray[j++] = 255;
                  }
                }
              }
              break;
            default:
              throw new Error("Unsupported color mode");
          }
        }
      };
      var totalBytesAllocated = 0;
      var maxMemoryUsageBytes = 0;
      function requestMemoryAllocation(increaseAmount = 0) {
        var totalMemoryImpactBytes = totalBytesAllocated + increaseAmount;
        if (totalMemoryImpactBytes > maxMemoryUsageBytes) {
          var exceededAmount = Math.ceil((totalMemoryImpactBytes - maxMemoryUsageBytes) / 1024 / 1024);
          throw new Error(`maxMemoryUsageInMB limit exceeded by at least ${exceededAmount}MB`);
        }
        totalBytesAllocated = totalMemoryImpactBytes;
      }
      constructor.resetMaxMemoryUsage = function(maxMemoryUsageBytes_) {
        totalBytesAllocated = 0;
        maxMemoryUsageBytes = maxMemoryUsageBytes_;
      };
      constructor.getBytesAllocated = function() {
        return totalBytesAllocated;
      };
      constructor.requestMemoryAllocation = requestMemoryAllocation;
      return constructor;
    })();
    if (typeof module2 !== "undefined") {
      module2.exports = decode;
    } else if (typeof window !== "undefined") {
      window["jpeg-js"] = window["jpeg-js"] || {};
      window["jpeg-js"].decode = decode;
    }
    function decode(jpegData, userOpts = {}) {
      var defaultOpts = {
        // "undefined" means "Choose whether to transform colors based on the image’s color model."
        colorTransform: void 0,
        useTArray: false,
        formatAsRGBA: true,
        tolerantDecoding: true,
        maxResolutionInMP: 100,
        // Don't decode more than 100 megapixels
        maxMemoryUsageInMB: 512
        // Don't decode if memory footprint is more than 512MB
      };
      var opts = { ...defaultOpts, ...userOpts };
      var arr = new Uint8Array(jpegData);
      var decoder = new JpegImage();
      decoder.opts = opts;
      JpegImage.resetMaxMemoryUsage(opts.maxMemoryUsageInMB * 1024 * 1024);
      decoder.parse(arr);
      var channels = opts.formatAsRGBA ? 4 : 3;
      var bytesNeeded = decoder.width * decoder.height * channels;
      try {
        JpegImage.requestMemoryAllocation(bytesNeeded);
        var image = {
          width: decoder.width,
          height: decoder.height,
          exifBuffer: decoder.exifBuffer,
          data: opts.useTArray ? new Uint8Array(bytesNeeded) : Buffer.alloc(bytesNeeded)
        };
        if (decoder.comments.length > 0) {
          image["comments"] = decoder.comments;
        }
      } catch (err) {
        if (err instanceof RangeError) {
          throw new Error("Could not allocate enough memory for the image. Required: " + bytesNeeded);
        }
        if (err instanceof ReferenceError) {
          if (err.message === "Buffer is not defined") {
            throw new Error("Buffer is not globally defined in this environment. Consider setting useTArray to true");
          }
        }
        throw err;
      }
      decoder.copyToImageData(image, opts.formatAsRGBA);
      return image;
    }
  }
});

// node_modules/jpeg-js/index.js
var require_jpeg_js = __commonJS({
  "node_modules/jpeg-js/index.js"(exports2, module2) {
    var encode = require_encoder();
    var decode = require_decoder();
    module2.exports = {
      encode,
      decode
    };
  }
});

// src/image.js
var require_image = __commonJS({
  "src/image.js"(exports2, module2) {
    "use strict";
    var fs2 = require("node:fs");
    var path2 = require("node:path");
    var { PNG } = require_png();
    var jpeg = require_jpeg_js();
    function create(w, h) {
      return { w, h, data: new Uint8Array(w * h * 4) };
    }
    function clone(img) {
      return { w: img.w, h: img.h, data: new Uint8Array(img.data) };
    }
    function readImage(file) {
      const buf = fs2.readFileSync(file);
      if (buf.length > 8 && buf[0] === 137 && buf[1] === 80 && buf[2] === 78 && buf[3] === 71) {
        const png = PNG.sync.read(buf);
        return { w: png.width, h: png.height, data: new Uint8Array(png.data) };
      }
      if (buf.length > 3 && buf[0] === 255 && buf[1] === 216) {
        const j = jpeg.decode(buf, { useTArray: true, formatAsRGBA: true, maxMemoryUsageInMB: 1024 });
        return { w: j.width, h: j.height, data: new Uint8Array(j.data) };
      }
      throw new Error(`\u4E0D\u652F\u6301\u7684\u56FE\u7247\u683C\u5F0F\uFF08\u53EA\u652F\u6301 PNG / JPEG\uFF09\uFF1A${file}`);
    }
    function writePng(file, img) {
      fs2.mkdirSync(path2.dirname(file), { recursive: true });
      const png = new PNG({ width: img.w, height: img.h });
      png.data = Buffer.from(img.data.buffer, img.data.byteOffset, img.data.byteLength);
      fs2.writeFileSync(file, PNG.sync.write(png, { colorType: 6 }));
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
          out.data[d] = img.data[s];
          out.data[d + 1] = img.data[s + 1];
          out.data[d + 2] = img.data[s + 2];
          out.data[d + 3] = img.data[s + 3];
        }
      }
      return out;
    }
    function blit(dst, src, dx, dy, over = false) {
      for (let y = 0; y < src.h; y++) {
        for (let x = 0; x < src.w; x++) {
          const tx = dx + x, ty = dy + y;
          if (tx < 0 || ty < 0 || tx >= dst.w || ty >= dst.h) continue;
          const s = idx(src, x, y);
          if (over && src.data[s + 3] === 0) continue;
          const d = idx(dst, tx, ty);
          dst.data[d] = src.data[s];
          dst.data[d + 1] = src.data[s + 1];
          dst.data[d + 2] = src.data[s + 2];
          dst.data[d + 3] = src.data[s + 3];
        }
      }
    }
    function scaleNearest(img, k) {
      const out = create(img.w * k, img.h * k);
      for (let y = 0; y < out.h; y++) {
        const sy = Math.floor(y / k);
        for (let x = 0; x < out.w; x++) {
          const s = idx(img, Math.floor(x / k), sy), d = idx(out, x, y);
          out.data[d] = img.data[s];
          out.data[d + 1] = img.data[s + 1];
          out.data[d + 2] = img.data[s + 2];
          out.data[d + 3] = img.data[s + 3];
        }
      }
      return out;
    }
    function binarizeAlpha(img) {
      const d = img.data;
      for (let i = 0; i < d.length; i += 4) {
        if (d[i + 3] < 128) {
          d[i] = 0;
          d[i + 1] = 0;
          d[i + 2] = 0;
          d[i + 3] = 0;
        } else d[i + 3] = 255;
      }
      return img;
    }
    function bbox(img) {
      let x0 = img.w, y0 = img.h, x1 = -1, y1 = -1;
      for (let y = 0; y < img.h; y++) {
        for (let x = 0; x < img.w; x++) {
          if (img.data[idx(img, x, y) + 3] > 0) {
            if (x < x0) x0 = x;
            if (y < y0) y0 = y;
            if (x > x1) x1 = x;
            if (y > y1) y1 = y;
          }
        }
      }
      if (x1 < 0) return null;
      return { x: x0, y: y0, w: x1 - x0 + 1, h: y1 - y0 + 1 };
    }
    function fill(img, rgba) {
      for (let i = 0; i < img.data.length; i += 4) {
        img.data[i] = rgba[0];
        img.data[i + 1] = rgba[1];
        img.data[i + 2] = rgba[2];
        img.data[i + 3] = rgba[3];
      }
      return img;
    }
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
    module2.exports = { create, clone, readImage, writePng, idx, crop, blit, scaleNearest, binarizeAlpha, bbox, fill, flatten };
  }
});

// src/mmpx.js
var require_mmpx = __commonJS({
  "src/mmpx.js"(exports2, module2) {
    "use strict";
    var { create } = require_image();
    function pack(d, i) {
      if (d[i + 3] === 0) return 0;
      return (d[i + 3] << 24 | d[i + 2] << 16 | d[i + 1] << 8 | d[i]) >>> 0;
    }
    function luma(c) {
      const a = c >>> 24;
      return ((c >>> 16 & 255) + (c >>> 8 & 255) + (c & 255) + 1) * (256 - a);
    }
    var allEq2 = (B, A0, A1) => B === A0 && B === A1;
    var allEq3 = (B, A0, A1, A2) => B === A0 && B === A1 && B === A2;
    var allEq4 = (B, A0, A1, A2, A3) => B === A0 && B === A1 && B === A2 && B === A3;
    var anyEq3 = (B, A0, A1, A2) => B === A0 || B === A1 || B === A2;
    var noneEq2 = (B, A0, A1) => B !== A0 && B !== A1;
    var noneEq4 = (B, A0, A1, A2, A3) => B !== A0 && B !== A1 && B !== A2 && B !== A3;
    function mmpx2x(img) {
      const W = img.w, H = img.h;
      const packed = new Uint32Array(W * H);
      for (let i = 0; i < W * H; i++) packed[i] = pack(img.data, i * 4);
      const src = (x, y) => {
        if (x < 0) x = 0;
        else if (x >= W) x = W - 1;
        if (y < 0) y = 0;
        else if (y >= H) y = H - 1;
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
            if (D === B && D !== H_ && D !== F && (El >= Dl || E === A) && anyEq3(E, A, C, G) && (El < Dl || A !== D || E !== P || E !== Q)) J = D;
            if (B === F && B !== D && B !== H_ && (El >= Bl || E === C) && anyEq3(E, A, C, I) && (El < Bl || C !== B || E !== P || E !== R)) K = B;
            if (H_ === D && H_ !== F && H_ !== B && (El >= Hl || E === G) && anyEq3(E, A, G, I) && (El < Hl || G !== H_ || E !== S || E !== Q)) L = H_;
            if (F === H_ && F !== B && F !== D && (El >= Fl || E === I) && anyEq3(E, C, G, I) && (El < Fl || I !== H_ || E !== R || E !== S)) M = F;
            if (E !== F && allEq4(E, C, I, D, Q) && allEq2(F, B, H_) && F !== src(x + 3, y)) {
              K = F;
              M = F;
            }
            if (E !== D && allEq4(E, A, G, F, R) && allEq2(D, B, H_) && D !== src(x - 3, y)) {
              J = D;
              L = D;
            }
            if (E !== H_ && allEq4(E, G, I, B, P) && allEq2(H_, D, F) && H_ !== src(x, y + 3)) {
              L = H_;
              M = H_;
            }
            if (E !== B && allEq4(E, A, C, H_, S) && allEq2(B, D, F) && B !== src(x, y - 3)) {
              J = B;
              K = B;
            }
            if (Bl < El && allEq4(E, G, H_, I, S) && noneEq4(E, A, D, C, F)) {
              J = B;
              K = B;
            }
            if (Hl < El && allEq4(E, A, B, C, P) && noneEq4(E, D, G, I, F)) {
              L = H_;
              M = H_;
            }
            if (Fl < El && allEq4(E, A, D, G, Q) && noneEq4(E, B, C, I, H_)) {
              K = F;
              M = F;
            }
            if (Dl < El && allEq4(E, C, F, I, R) && noneEq4(E, B, A, G, H_)) {
              J = D;
              L = D;
            }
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
          const o = y * 2 * OW + x * 2;
          out[o] = J;
          out[o + 1] = K;
          out[o + OW] = L;
          out[o + OW + 1] = M;
        }
      }
      const res = create(W * 2, H * 2);
      for (let i = 0; i < out.length; i++) {
        const c = out[i], d = i * 4;
        res.data[d] = c & 255;
        res.data[d + 1] = c >>> 8 & 255;
        res.data[d + 2] = c >>> 16 & 255;
        res.data[d + 3] = c >>> 24;
      }
      return res;
    }
    function upscale(img, k) {
      if (k === 1) return img;
      if (k === 2) return mmpx2x(img);
      if (k === 4) return mmpx2x(mmpx2x(img));
      const { scaleNearest } = require_image();
      return scaleNearest(img, k);
    }
    module2.exports = { mmpx2x, upscale };
  }
});

// src/color.js
var require_color = __commonJS({
  "src/color.js"(exports2, module2) {
    "use strict";
    function toLinear(c) {
      c /= 255;
      return c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
    }
    function fromLinear(c) {
      const v = c <= 31308e-7 ? c * 12.92 : 1.055 * Math.pow(c, 1 / 2.4) - 0.055;
      return Math.max(0, Math.min(255, Math.round(v * 255)));
    }
    function rgbToOklab(r, g, b) {
      const lr = toLinear(r), lg = toLinear(g), lb = toLinear(b);
      const l = Math.cbrt(0.4122214708 * lr + 0.5363325363 * lg + 0.0514459929 * lb);
      const m = Math.cbrt(0.2119034982 * lr + 0.6806995451 * lg + 0.1073969566 * lb);
      const s = Math.cbrt(0.0883024619 * lr + 0.2817188376 * lg + 0.6299787005 * lb);
      return [
        0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s,
        1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s,
        0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s
      ];
    }
    function oklabToRgb(L, a, b) {
      const l_ = L + 0.3963377774 * a + 0.2158037573 * b;
      const m_ = L - 0.1055613458 * a - 0.0638541728 * b;
      const s_ = L - 0.0894841775 * a - 1.291485548 * b;
      const l = l_ * l_ * l_, m = m_ * m_ * m_, s = s_ * s_ * s_;
      return [
        fromLinear(4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s),
        fromLinear(-1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s),
        fromLinear(-0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s)
      ];
    }
    function dist(p, q) {
      const dL = p[0] - q[0], da = p[1] - q[1], db = p[2] - q[2];
      return Math.sqrt(dL * dL + da * da + db * db);
    }
    var key = (r, g, b) => r << 16 | g << 8 | b;
    var hex = (rgb) => "#" + rgb.map((v) => v.toString(16).padStart(2, "0")).join("");
    module2.exports = { rgbToOklab, oklabToRgb, dist, key, hex };
  }
});

// src/palette.js
var require_palette = __commonJS({
  "src/palette.js"(exports2, module2) {
    "use strict";
    var { rgbToOklab, oklabToRgb, dist, key, hex } = require_color();
    function analyze(images) {
      const counts = /* @__PURE__ */ new Map();
      const pairs = /* @__PURE__ */ new Map();
      for (const img of images) {
        const d = img.data;
        for (let y = 0; y < img.h; y++) {
          for (let x = 0; x < img.w; x++) {
            const i = (y * img.w + x) * 4;
            if (d[i + 3] === 0) continue;
            const k = key(d[i], d[i + 1], d[i + 2]);
            counts.set(k, (counts.get(k) || 0) + 1);
            for (const [nx, ny] of [[x + 1, y], [x, y + 1]]) {
              if (nx >= img.w || ny >= img.h) continue;
              const j = (ny * img.w + nx) * 4;
              if (d[j + 3] === 0) continue;
              const k2 = key(d[j], d[j + 1], d[j + 2]);
              if (k2 === k) continue;
              const pk = k < k2 ? `${k}:${k2}` : `${k2}:${k}`;
              pairs.set(pk, (pairs.get(pk) || 0) + 1);
            }
          }
        }
      }
      return { counts, pairs };
    }
    var unkey = (k) => [k >> 16 & 255, k >> 8 & 255, k & 255];
    function buildLockedPalette(images, opts = {}) {
      const { counts, pairs } = analyze(images);
      const minPair = opts.minPairDistance ?? 0.04;
      const maxPair = opts.maxPairDistance ?? 0.32;
      const originals = [...counts.entries()].sort((a, b) => b[1] - a[1]).map(([k, n]) => {
        const rgb = unkey(k);
        return { rgb, lab: rgbToOklab(...rgb), count: n, original: true };
      });
      const maxExtra = opts.maxExtra ?? Math.min(48, Math.max(8, originals.length));
      const extras = [];
      const sortedPairs = [...pairs.entries()].sort((a, b) => b[1] - a[1]);
      for (const [pk] of sortedPairs) {
        if (extras.length >= maxExtra) break;
        const [k1, k2] = pk.split(":").map(Number);
        const c1 = unkey(k1), c2 = unkey(k2);
        const l1 = rgbToOklab(...c1), l2 = rgbToOklab(...c2);
        const d = dist(l1, l2);
        if (d < minPair || d > maxPair) continue;
        const mid = [(l1[0] + l2[0]) / 2, (l1[1] + l2[1]) / 2, (l1[2] + l2[2]) / 2];
        const rgb = oklabToRgb(...mid);
        const lab = rgbToOklab(...rgb);
        const all = originals.concat(extras);
        if (all.some((p) => dist(p.lab, lab) < 0.02)) continue;
        extras.push({ rgb, lab, count: 0, original: false, between: [hex(c1), hex(c2)] });
      }
      const shadeCount = opts.shadeColors ?? 16;
      const shades = [];
      for (const o of originals.slice(0, shadeCount)) {
        for (const dir of [-1, 1]) {
          const [L, a, b] = o.lab;
          const dL = dir < 0 ? -0.075 : 0.06;
          const nl = Math.max(0.05, Math.min(0.97, L + dL));
          const shift = dir < 0 ? 0.92 : 1.04;
          const rgb = oklabToRgb(nl, a * shift, b * shift);
          const lab = rgbToOklab(...rgb);
          const all = originals.concat(extras, shades);
          if (all.some((p) => dist(p.lab, lab) < 0.025)) continue;
          shades.push({ rgb, lab, count: 0, original: false, shadeOf: hex(o.rgb) });
        }
      }
      return originals.concat(extras, shades);
    }
    function relatedIndices(palette, neighbourHexes) {
      const set = new Set(neighbourHexes);
      const out = [];
      for (let i = 0; i < palette.length; i++) {
        const p = palette[i];
        const h = hex(p.rgb);
        if (p.original && set.has(h)) out.push(i);
        else if (p.between && set.has(p.between[0]) && set.has(p.between[1])) out.push(i);
        else if (p.shadeOf && set.has(p.shadeOf)) out.push(i);
      }
      return out;
    }
    function toJson(palette) {
      return palette.map((p) => ({ hex: hex(p.rgb), original: p.original, count: p.count, between: p.between, shadeOf: p.shadeOf }));
    }
    function fromJson(list) {
      return list.map((p) => {
        const rgb = [1, 3, 5].map((i) => parseInt(p.hex.slice(i, i + 2), 16));
        return { rgb, lab: rgbToOklab(...rgb), original: p.original, count: p.count || 0, between: p.between, shadeOf: p.shadeOf };
      });
    }
    function makeQuantizer(palette) {
      const cache = /* @__PURE__ */ new Map();
      return function nearest(r, g, b) {
        const k = key(r, g, b);
        let hit = cache.get(k);
        if (hit !== void 0) return hit;
        const lab = rgbToOklab(r, g, b);
        let best = 0, bd = Infinity;
        for (let i = 0; i < palette.length; i++) {
          const d = dist(lab, palette[i].lab);
          if (d < bd) {
            bd = d;
            best = i;
          }
        }
        cache.set(k, best);
        return best;
      };
    }
    function pickBackground(palette) {
      const candidates = [[255, 0, 255], [0, 255, 0], [0, 255, 255], [255, 255, 0], [0, 0, 255]];
      let best = candidates[0], bd = -1;
      for (const c of candidates) {
        const lab = rgbToOklab(...c);
        const d = Math.min(...palette.map((p) => dist(p.lab, lab)));
        if (d > bd) {
          bd = d;
          best = c;
        }
      }
      return best;
    }
    module2.exports = { analyze, buildLockedPalette, relatedIndices, toJson, fromJson, makeQuantizer, pickBackground };
  }
});

// src/cleanup.js
var require_cleanup = __commonJS({
  "src/cleanup.js"(exports2, module2) {
    "use strict";
    var { create, idx, bbox } = require_image();
    var { rgbToOklab, dist, key, hex } = require_color();
    var { makeQuantizer, relatedIndices } = require_palette();
    var hexOf = (r, g, b) => hex([r, g, b]);
    function removeBackground(src, opts = {}) {
      const img = { w: src.w, h: src.h, data: new Uint8Array(src.data) };
      const d = img.data;
      const border = [];
      for (let x = 0; x < img.w; x++) border.push(idx(img, x, 0), idx(img, x, img.h - 1));
      for (let y = 0; y < img.h; y++) border.push(idx(img, 0, y), idx(img, img.w - 1, y));
      const hasAlpha = border.some((i) => d[i + 3] < 250);
      if (hasAlpha) {
        for (let i = 0; i < d.length; i += 4) if (d[i + 3] < 128) d[i + 3] = 0;
        else d[i + 3] = 255;
        return { img, background: null };
      }
      const bins = /* @__PURE__ */ new Map();
      for (const i of border) {
        const k = key(d[i] >> 3, d[i + 1] >> 3, d[i + 2] >> 3);
        const e = bins.get(k) || { n: 0, r: 0, g: 0, b: 0 };
        e.n++;
        e.r += d[i];
        e.g += d[i + 1];
        e.b += d[i + 2];
        bins.set(k, e);
      }
      const top = [...bins.values()].sort((a, b) => b.n - a.n)[0];
      const bg = [top.r / top.n, top.g / top.n, top.b / top.n].map(Math.round);
      const bgLab = rgbToOklab(...bg);
      const tol = opts.tolerance ?? 0.12;
      const near = new Uint8Array(img.w * img.h);
      for (let p = 0; p < img.w * img.h; p++) {
        const i = p * 4;
        const dd = dist(rgbToOklab(d[i], d[i + 1], d[i + 2]), bgLab);
        if (dd < tol) {
          d[i + 3] = 0;
        } else if (dd < tol * 2) near[p] = 1;
      }
      for (let pass = 0; pass < 2; pass++) {
        for (let y = 0; y < img.h; y++) {
          for (let x = 0; x < img.w; x++) {
            const p = y * img.w + x;
            if (!near[p] || d[p * 4 + 3] === 0) continue;
            const nb = [[x - 1, y], [x + 1, y], [x, y - 1], [x, y + 1]];
            if (nb.some(([nx, ny]) => nx < 0 || ny < 0 || nx >= img.w || ny >= img.h || d[(ny * img.w + nx) * 4 + 3] === 0)) {
              d[p * 4 + 3] = 0;
            }
          }
        }
      }
      for (let i = 0; i < d.length; i += 4) if (d[i + 3] !== 0) d[i + 3] = 255;
      return { img, background: bg };
    }
    function contentBox(img, minFrac = 0.02) {
      const W = img.w, H = img.h, d = img.data;
      const label = new Int32Array(W * H).fill(-1);
      const comps = [];
      const stack = [];
      for (let p = 0; p < W * H; p++) {
        if (d[p * 4 + 3] === 0 || label[p] !== -1) continue;
        const c = { n: 0, x0: W, y0: H, x1: -1, y1: -1 };
        const id = comps.length;
        comps.push(c);
        label[p] = id;
        stack.push(p);
        while (stack.length) {
          const q = stack.pop();
          const x = q % W, y = (q - x) / W;
          c.n++;
          if (x < c.x0) c.x0 = x;
          if (y < c.y0) c.y0 = y;
          if (x > c.x1) c.x1 = x;
          if (y > c.y1) c.y1 = y;
          const nbs = [x > 0 ? q - 1 : -1, x < W - 1 ? q + 1 : -1, y > 0 ? q - W : -1, y < H - 1 ? q + W : -1];
          for (const r of nbs) {
            if (r < 0 || label[r] !== -1 || d[r * 4 + 3] === 0) continue;
            label[r] = id;
            stack.push(r);
          }
        }
      }
      if (!comps.length) return null;
      const biggest = Math.max(...comps.map((c) => c.n));
      let x0 = W, y0 = H, x1 = -1, y1 = -1;
      for (const c of comps) {
        if (c.n < biggest * minFrac) continue;
        x0 = Math.min(x0, c.x0);
        y0 = Math.min(y0, c.y0);
        x1 = Math.max(x1, c.x1);
        y1 = Math.max(y1, c.y1);
      }
      return { x: x0, y: y0, w: x1 - x0 + 1, h: y1 - y0 + 1 };
    }
    function resampleToGrid(img, box, tw, th, palette, nearest, allowedFor) {
      const out = create(tw, th);
      const votes = new Int32Array(palette.length);
      const labCache = /* @__PURE__ */ new Map();
      const labOf = (r, g, b) => {
        const k = key(r, g, b);
        let v = labCache.get(k);
        if (!v) {
          v = rgbToOklab(r, g, b);
          labCache.set(k, v);
        }
        return v;
      };
      const wdist = (p, q) => {
        const dL = (p[0] - q[0]) * 1.6, da = p[1] - q[1], db = p[2] - q[2];
        return dL * dL + da * da + db * db;
      };
      for (let ty = 0; ty < th; ty++) {
        const sy0 = Math.max(0, Math.min(img.h - 1, box.y + Math.floor(ty * box.h / th)));
        const sy1 = Math.max(sy0 + 1, Math.min(img.h, box.y + Math.floor((ty + 1) * box.h / th)));
        for (let tx = 0; tx < tw; tx++) {
          const sx0 = Math.max(0, Math.min(img.w - 1, box.x + Math.floor(tx * box.w / tw)));
          const sx1 = Math.max(sx0 + 1, Math.min(img.w, box.x + Math.floor((tx + 1) * box.w / tw)));
          let opaque = 0, total = 0;
          for (let y = sy0; y < sy1; y++) for (let x = sx0; x < sx1; x++) {
            total++;
            if (img.data[idx(img, x, y) + 3] > 0) opaque++;
          }
          if (opaque * 2 < total) continue;
          const cw = sx1 - sx0, ch = sy1 - sy0;
          const ix = cw >= 4 ? Math.floor(cw * 0.2) : 0, iy = ch >= 4 ? Math.floor(ch * 0.2) : 0;
          votes.fill(0);
          const allowed = allowedFor ? allowedFor(tx, ty) : null;
          const pick = (r, g, b) => {
            if (!allowed || !allowed.length) return nearest(r, g, b);
            const lab = labOf(r, g, b);
            let best2 = allowed[0], bd = Infinity;
            for (const a of allowed) {
              const d = wdist(lab, palette[a].lab);
              if (d < bd) {
                bd = d;
                best2 = a;
              }
            }
            return best2;
          };
          let any = false;
          for (let y = sy0 + iy; y < sy1 - iy; y++) for (let x = sx0 + ix; x < sx1 - ix; x++) {
            const i = idx(img, x, y);
            if (img.data[i + 3] === 0) continue;
            votes[pick(img.data[i], img.data[i + 1], img.data[i + 2])]++;
            any = true;
          }
          if (!any) {
            for (let y = sy0; y < sy1; y++) for (let x = sx0; x < sx1; x++) {
              const i = idx(img, x, y);
              if (img.data[i + 3] === 0) continue;
              votes[pick(img.data[i], img.data[i + 1], img.data[i + 2])]++;
            }
          }
          let best = 0;
          for (let k = 1; k < votes.length; k++) if (votes[k] > votes[best]) best = k;
          const o = idx(out, tx, ty);
          const rgb = palette[best].rgb;
          out.data[o] = rgb[0];
          out.data[o + 1] = rgb[1];
          out.data[o + 2] = rgb[2];
          out.data[o + 3] = 255;
        }
      }
      return out;
    }
    function isEdge(img, x, y) {
      for (const [nx, ny] of [[x - 1, y], [x + 1, y], [x, y - 1], [x, y + 1]]) {
        if (nx < 0 || ny < 0 || nx >= img.w || ny >= img.h) return true;
        if (img.data[idx(img, nx, ny) + 3] === 0) return true;
      }
      return false;
    }
    function findOptimalAiBox(keyed, aiBox, base, baseBox) {
      const baseAspect = baseBox.w / Math.max(1, baseBox.h);
      const aiAspect = aiBox.w / Math.max(1, aiBox.h);
      const whCands = [{ w: aiBox.w, h: aiBox.h }];
      if (aiAspect > baseAspect * 1.06) {
        for (const factor of [1, 1.05, 0.96]) {
          whCands.push({ w: Math.round(aiBox.h * baseAspect * factor), h: aiBox.h });
        }
      } else if (aiAspect < baseAspect * 0.94) {
        for (const factor of [1, 0.95, 1.05]) {
          whCands.push({ w: Math.round(aiBox.h * baseAspect * factor), h: aiBox.h });
          whCands.push({ w: aiBox.w, h: Math.round(aiBox.w / baseAspect * factor) });
        }
      }
      const samples = [];
      const step = Math.max(1, Math.floor(Math.min(baseBox.w, baseBox.h) / 18));
      for (let ty = 1; ty < baseBox.h - 1; ty += step) {
        for (let tx = 1; tx < baseBox.w - 1; tx += step) {
          const bx = baseBox.x + tx, by = baseBox.y + ty;
          const bi = idx(base, bx, by);
          if (base.data[bi + 3] === 0) continue;
          samples.push({
            u: (tx + 0.5) / baseBox.w,
            v: (ty + 0.5) / baseBox.h,
            lab: rgbToOklab(base.data[bi], base.data[bi + 1], base.data[bi + 2])
          });
        }
      }
      if (!samples.length) return aiBox;
      const cx0 = aiBox.x + aiBox.w / 2;
      const cy0 = aiBox.y + aiBox.h / 2;
      let bestBox = aiBox;
      let bestScore = Infinity;
      for (const wh of whCands) {
        if (wh.w < 4 || wh.h < 4) continue;
        for (const dyFrac of [-0.05, -0.025, 0, 0.025, 0.05]) {
          for (const dxFrac of [-0.06, -0.03, 0, 0.03, 0.06]) {
            const bx = Math.round(cx0 - wh.w / 2 + dxFrac * wh.w);
            const by = Math.round(cy0 - wh.h / 2 + dyFrac * wh.h);
            let cost = 0;
            for (const s of samples) {
              const sx = Math.max(0, Math.min(keyed.w - 1, Math.floor(bx + s.u * wh.w)));
              const sy = Math.max(0, Math.min(keyed.h - 1, Math.floor(by + s.v * wh.h)));
              const ki = idx(keyed, sx, sy);
              if (keyed.data[ki + 3] === 0) {
                cost += 0.45;
              } else {
                const kLab = rgbToOklab(keyed.data[ki], keyed.data[ki + 1], keyed.data[ki + 2]);
                cost += dist(s.lab, kLab);
              }
            }
            const aspectRatioErr = Math.abs(wh.w / wh.h / baseAspect - 1);
            const score = cost / samples.length + aspectRatioErr * 0.12;
            if (score < bestScore) {
              bestScore = score;
              bestBox = { x: bx, y: by, w: wh.w, h: wh.h };
            }
          }
        }
      }
      return bestBox;
    }
    function buildSameFamilyAllowed(base, baseBox, palette, opts = {}) {
      const familyDist = opts.familyDist ?? 0.24;
      const neighborSwapDist = opts.neighborSwapDist ?? 0.15;
      const palByHex = /* @__PURE__ */ new Map();
      const shadesByHex = /* @__PURE__ */ new Map();
      const betweenByPair = /* @__PURE__ */ new Map();
      for (let i = 0; i < palette.length; i++) {
        const p = palette[i];
        const h = hex(p.rgb);
        if (p.original) palByHex.set(h, i);
        if (p.shadeOf) {
          if (!shadesByHex.has(p.shadeOf)) shadesByHex.set(p.shadeOf, []);
          shadesByHex.get(p.shadeOf).push(i);
        }
        if (p.between) {
          const k1 = `${p.between[0]}:${p.between[1]}`;
          const k2 = `${p.between[1]}:${p.between[0]}`;
          betweenByPair.set(k1, i);
          betweenByPair.set(k2, i);
        }
      }
      const labByHex = /* @__PURE__ */ new Map();
      const getLab = (r, g, b, h) => {
        let v = labByHex.get(h);
        if (!v) {
          v = rgbToOklab(r, g, b);
          labByHex.set(h, v);
        }
        return v;
      };
      const isDarkOutlineBase = (bx, by) => {
        const i = idx(base, bx, by);
        if (base.data[i + 3] === 0) return false;
        const lab = rgbToOklab(base.data[i], base.data[i + 1], base.data[i + 2]);
        return lab[0] < 0.34;
      };
      const memo = /* @__PURE__ */ new Map();
      return (tx, ty) => {
        const bx = baseBox.x + tx, by = baseBox.y + ty;
        const bi = idx(base, bx, by);
        if (base.data[bi + 3] === 0) return [];
        const br = base.data[bi], bg = base.data[bi + 1], bb = base.data[bi + 2];
        const bHex = hexOf(br, bg, bb);
        const bLab = getLab(br, bg, bb, bHex);
        const nearEdge = isEdge(base, bx, by) || [[bx - 1, by], [bx + 1, by], [bx, by - 1], [bx, by + 1]].some(
          ([nx, ny]) => nx >= 0 && ny >= 0 && nx < base.w && ny < base.h && base.data[idx(base, nx, ny) + 3] > 0 && isEdge(base, nx, ny)
        );
        const nbHexes = [];
        for (const [nx, ny] of [[bx - 1, by], [bx + 1, by], [bx, by - 1], [bx, by + 1]]) {
          if (nx < 0 || ny < 0 || nx >= base.w || ny >= base.h) continue;
          const ni = idx(base, nx, ny);
          if (base.data[ni + 3] === 0) continue;
          const nHex = hexOf(base.data[ni], base.data[ni + 1], base.data[ni + 2]);
          if (nHex !== bHex) nbHexes.push([nHex, getLab(base.data[ni], base.data[ni + 1], base.data[ni + 2], nHex)]);
        }
        const mk = bHex + "|" + (nearEdge ? "E" : "I") + "|" + nbHexes.map((x) => x[0]).sort().join(",");
        const cached = memo.get(mk);
        if (cached) return cached;
        const out = /* @__PURE__ */ new Set();
        const biPal = palByHex.get(bHex);
        if (biPal !== void 0) out.add(biPal);
        const shades = shadesByHex.get(bHex) || [];
        for (const si of shades) {
          if (nearEdge && !isDarkOutlineBase(bx, by) && palette[si].lab[0] < bLab[0] - 0.1) continue;
          out.add(si);
        }
        for (const [nHex, nLab] of nbHexes) {
          const d = dist(bLab, nLab);
          const darkInvasion = bLab[0] > 0.55 && nLab[0] < 0.42;
          if (darkInvasion) continue;
          if (d <= familyDist) {
            const midIdx = betweenByPair.get(`${bHex}:${nHex}`);
            if (midIdx !== void 0) out.add(midIdx);
          }
          if (d <= neighborSwapDist) {
            const niPal = palByHex.get(nHex);
            if (niPal !== void 0) out.add(niPal);
          }
        }
        const arr = [...out];
        memo.set(mk, arr);
        return arr;
      };
    }
    function cleanupFrame(ai, base, palette, opts = {}) {
      const lockSilhouette = opts.lockSilhouette !== false;
      const lockOutline = opts.lockOutline !== false;
      const nearest = makeQuantizer(palette);
      const { img: keyed, background } = removeBackground(ai, opts);
      const rawAiBox = contentBox(keyed, opts.minComponent ?? 0.02);
      const baseBox = bbox(base);
      if (!rawAiBox) throw new Error("AI \u7A3F\u91CC\u6CA1\u6709\u627E\u5230\u89D2\u8272\uFF08\u53BB\u80CC\u666F\u540E\u4E3A\u7A7A\uFF09\uFF0C\u8BF7\u68C0\u67E5\u80CC\u666F\u662F\u5426\u4E3A\u7EAF\u8272");
      if (!baseBox) throw new Error("\u5E95\u7A3F\u4E3A\u7A7A\u5E27");
      const aiBox = opts.optimalAlign ? findOptimalAiBox(keyed, rawAiBox, base, baseBox) : rawAiBox;
      let allowedFor = null;
      if (opts.sameFamilyLock) {
        allowedFor = buildSameFamilyAllowed(base, baseBox, palette, opts);
      } else {
        const regionRadius = opts.regionLock === false ? -1 : opts.regionRadius ?? 1;
        if (regionRadius >= 0) {
          const memo = /* @__PURE__ */ new Map();
          allowedFor = (tx, ty) => {
            const bx = baseBox.x + tx, by = baseBox.y + ty;
            const hexes = /* @__PURE__ */ new Set();
            for (let yy = by - regionRadius; yy <= by + regionRadius; yy++) {
              for (let xx = bx - regionRadius; xx <= bx + regionRadius; xx++) {
                if (xx < 0 || yy < 0 || xx >= base.w || yy >= base.h) continue;
                const i = idx(base, xx, yy);
                if (base.data[i + 3] === 0) continue;
                hexes.add(hexOf(base.data[i], base.data[i + 1], base.data[i + 2]));
              }
            }
            const k = [...hexes].sort().join(",");
            let v = memo.get(k);
            if (!v) {
              v = relatedIndices(palette, [...hexes]);
              memo.set(k, v);
            }
            return v;
          };
        }
      }
      const sampled = resampleToGrid(keyed, aiBox, baseBox.w, baseBox.h, palette, nearest, allowedFor);
      const out = create(base.w, base.h);
      let filled = 0, outlined = 0, dropped = 0;
      for (let y = 0; y < base.h; y++) {
        for (let x = 0; x < base.w; x++) {
          const b = idx(base, x, y), o = idx(out, x, y);
          const sx = x - baseBox.x, sy = y - baseBox.y;
          const inBox = sx >= 0 && sy >= 0 && sx < baseBox.w && sy < baseBox.h;
          const s = inBox ? idx(sampled, sx, sy) : -1;
          const aiOpaque = s >= 0 && sampled.data[s + 3] > 0;
          const baseOpaque = base.data[b + 3] > 0;
          let src = null;
          if (lockSilhouette) {
            if (!baseOpaque) {
              if (aiOpaque) dropped++;
              continue;
            }
            if (lockOutline && isEdge(base, x, y)) {
              src = [base.data, b];
              outlined++;
            } else if (aiOpaque) src = [sampled.data, s];
            else {
              src = [base.data, b];
              filled++;
            }
          } else if (aiOpaque) src = [sampled.data, s];
          if (!src) continue;
          let [sd, si] = src;
          let r = sd[si], g = sd[si + 1], bl = sd[si + 2];
          if (sd === base.data) {
            const q = palette[nearest(r, g, bl)].rgb;
            r = q[0];
            g = q[1];
            bl = q[2];
          }
          out.data[o] = r;
          out.data[o + 1] = g;
          out.data[o + 2] = bl;
          out.data[o + 3] = 255;
        }
      }
      return {
        img: out,
        info: { background, aiBox, baseBox, filledFromBase: filled, outlinePixels: outlined, droppedOutside: dropped }
      };
    }
    module2.exports = { removeBackground, contentBox, resampleToGrid, cleanupFrame };
  }
});

// src/qa.js
var require_qa = __commonJS({
  "src/qa.js"(exports2, module2) {
    "use strict";
    var { create, idx, scaleNearest } = require_image();
    var { rgbToOklab, dist, key } = require_color();
    var { makeQuantizer } = require_palette();
    function downscale(img, k) {
      const out = create(Math.floor(img.w / k), Math.floor(img.h / k));
      for (let y = 0; y < out.h; y++) {
        for (let x = 0; x < out.w; x++) {
          const counts = /* @__PURE__ */ new Map();
          let opaque = 0;
          for (let yy = 0; yy < k; yy++) for (let xx = 0; xx < k; xx++) {
            const i = idx(img, x * k + xx, y * k + yy);
            if (img.data[i + 3] === 0) continue;
            opaque++;
            const c = key(img.data[i], img.data[i + 1], img.data[i + 2]);
            counts.set(c, (counts.get(c) || 0) + 1);
          }
          if (opaque * 2 < k * k) continue;
          let best = 0, bn = -1;
          for (const [c, n] of counts) if (n > bn) {
            bn = n;
            best = c;
          }
          const o = idx(out, x, y);
          out.data[o] = best >> 16 & 255;
          out.data[o + 1] = best >> 8 & 255;
          out.data[o + 2] = best & 255;
          out.data[o + 3] = 255;
        }
      }
      return out;
    }
    var DEFAULT_THRESHOLDS = { silhouette: 0.9, colorMatch: 0.75, colorBalance: 0.8, palette: 0.99 };
    function rampGroups(originals, threshold = 0.09) {
      const order = originals.map((_, i) => i).sort((a, b) => (originals[b].count || 0) - (originals[a].count || 0));
      const leaders = [];
      const group = new Array(originals.length);
      for (const i of order) {
        let best = -1, bd = threshold;
        for (let g = 0; g < leaders.length; g++) {
          const d = dist(originals[i].lab, originals[leaders[g]].lab);
          if (d < bd) {
            bd = d;
            best = g;
          }
        }
        if (best < 0) {
          leaders.push(i);
          best = leaders.length - 1;
        }
        group[i] = best;
      }
      return group;
    }
    function measure(hd, orig, palette, k, thresholds = {}) {
      const t = { ...DEFAULT_THRESHOLDS, ...thresholds };
      const down = downscale(hd, k);
      let inter = 0, union = 0, both = 0, close = 0;
      const originals = palette.filter((p) => p.original);
      const nearestOrigColor = makeQuantizer(originals);
      const group = rampGroups(originals);
      const nearestOrig = (r, g, b) => group[nearestOrigColor(r, g, b)];
      const nGroups = Math.max(1, ...group.map((g) => g + 1));
      const hA = new Float64Array(nGroups), hB = new Float64Array(nGroups);
      let nA = 0, nB = 0;
      for (let y = 0; y < orig.h; y++) {
        for (let x = 0; x < orig.w; x++) {
          const a = idx(down, x, y), b = idx(orig, x, y);
          const oa = down.data[a + 3] > 0, ob = orig.data[b + 3] > 0;
          if (oa || ob) union++;
          if (oa && ob) {
            inter++;
            both++;
            const da = rgbToOklab(down.data[a], down.data[a + 1], down.data[a + 2]);
            const db = rgbToOklab(orig.data[b], orig.data[b + 1], orig.data[b + 2]);
            if (dist(da, db) < 0.12) close++;
          }
          if (oa) {
            hA[nearestOrig(down.data[a], down.data[a + 1], down.data[a + 2])]++;
            nA++;
          }
          if (ob) {
            hB[nearestOrig(orig.data[b], orig.data[b + 1], orig.data[b + 2])]++;
            nB++;
          }
        }
      }
      let l1 = 0;
      for (let i = 0; i < hA.length; i++) l1 += Math.abs(hA[i] / (nA || 1) - hB[i] / (nB || 1));
      const palSet = new Set(palette.map((p) => key(...p.rgb)));
      const plain = scaleNearest(orig, k);
      let hdOpaque = 0, inPal = 0, differs = 0;
      for (let i = 0; i < hd.data.length; i += 4) {
        if (hd.data[i + 3] === 0) continue;
        hdOpaque++;
        if (palSet.has(key(hd.data[i], hd.data[i + 1], hd.data[i + 2]))) inPal++;
        if (plain.data[i + 3] === 0 || plain.data[i] !== hd.data[i] || plain.data[i + 1] !== hd.data[i + 1] || plain.data[i + 2] !== hd.data[i + 2]) differs++;
      }
      const m = {
        silhouette: union ? inter / union : 1,
        colorMatch: both ? close / both : 1,
        colorBalance: 1 - l1 / 2,
        palette: hdOpaque ? inPal / hdOpaque : 1,
        detail: hdOpaque ? differs / hdOpaque : 0
      };
      const failed = Object.keys(t).filter((name) => m[name] < t[name]);
      for (const name of Object.keys(m)) m[name] = Math.round(m[name] * 1e3) / 1e3;
      return { metrics: m, thresholds: t, pass: failed.length === 0, failed, shrunk: down };
    }
    module2.exports = { downscale, measure, DEFAULT_THRESHOLDS };
  }
});

// src/classify.js
var require_classify = __commonJS({
  "src/classify.js"(exports2, module2) {
    "use strict";
    var { rgbToOklab, dist } = require_color();
    var ARCHETYPE_LABELS = {
      chibi_humanoid_walk: "Q\u7248\u4EBA\u5F62\u884C\u8D70\u52A8\u753B\uFF08\u5706\u8138\u62A4\u773C + \u5E27\u95F4\u9632\u6296\uFF09",
      hero_battle: "\u4E3B\u89D2\u6218\u6597\u7ACB\u7ED8\uFF08\u4FDD\u6301\u4EBA\u8BBE + \u6B66\u5668\u7532\u80C4\uFF09",
      monster_humanoid: "\u4EBA\u5F62\u602A\u7269 / \u9A91\u58EB / \u796D\u53F8\uFF08\u62A4\u8138\u62A4\u7532\uFF09",
      monster_slime_elemental: "\u8F6F\u4F53 / \u53F2\u83B1\u59C6 / \u5143\u7D20\u9B54\u6CD5\u4F53\uFF08\u901A\u900F\u9AD8\u5149\uFF09",
      monster_beast_winged: "\u98DE\u517D / \u9B54\u517D / \u690D\u7269\u7CFB\u602A\u7269\uFF08\u7FBD\u9CDE\u690D\u7EB9\uFF09",
      monster_general: "\u7ECF\u5178 JRPG \u602A\u7269\u6218\u6597\u56FE\uFF08\u6750\u8D28\u5149\u5F71\u589E\u5F3A\uFF09",
      animated_special: "\u591A\u5E27\u7279\u6B8A\u4E8B\u4EF6\u52A8\u753B\u6761\uFF08\u9010\u5E27\u9501\u683C + \u9632\u6296\uFF09",
      large_special: "\u5927\u578B\u96D5\u50CF / \u8F7D\u5177 / \u5DE8\u578B Boss\uFF08\u5927\u753B\u5E45\u7CBE\u7EC6\u7ED3\u6784\uFF09",
      tileset: "\u5730\u56FE\u74E6\u7247\u96C6\uFF08\u4E25\u683C\u7F51\u683C + \u65E0\u7F1D\u62FC\u63A5\uFF09",
      prop_3d: "3D \u573A\u666F\u7ACB\u4F53\u9053\u5177\uFF08\u6750\u8D28\u5B9A\u5411 + \u5355\u5C42\u51C0\u8FB9\uFF09"
    };
    var PROP_MATERIALS = {
      wood: {
        keys: ["barrel", "crate", "fence", "bridge", "signpost", "bookshelf", "chest", "\u6728", "\u7BB1", "\u6876", "\u680F", "\u724C", "\u4E66\u67B6"],
        label: "\u6728\u8D28\u7EB9\u7406\u4E0E\u91D1\u5C5E\u5305\u8FB9",
        en: "warm wood grain planks, beveled edges, subtle iron brackets/nails"
      },
      stone: {
        keys: ["rock", "wall", "pillar", "statue", "well", "arch", "fountain", "\u77F3", "\u5CA9", "\u67F1", "\u5899", "\u4E95", "\u96D5", "\u55B7\u6CC9", "\u62F1\u95E8"],
        label: "\u77F3\u96D5\u7816\u7EB9\u4E0E\u98CE\u5316\u8D28\u611F",
        en: "chiseled stone blocks, subtle moss/weathering cracks, crisp architectural highlights"
      },
      foliage: {
        keys: ["tree", "bush", "flower", "\u6811", "\u677E", "\u704C\u6728", "\u82B1"],
        label: "\u690D\u7269\u53F6\u7247\u7C07\u4E0E\u81EA\u7136\u5149\u6591",
        en: "layered leaf clusters, dappled sunlit highlights and deep foliage shadows"
      },
      crystal_light: {
        keys: ["crystal", "torch", "lamp", "gem", "\u6C34\u6676", "\u5B9D\u77F3", "\u706B\u628A", "\u8DEF\u706F"],
        label: "\u6676\u9762\u6298\u5C04 / \u6696\u5149\u5149\u6E90",
        en: "faceted crystal specular shine or crisp warm flame core with metallic bracket (no soft outer halo)"
      },
      roof: {
        keys: ["roof", "house", "\u5C4B\u9876", "\u6C11\u5C45"],
        label: "\u74E6\u7247\u6392\u5217\u4E0E\u5C4B\u6A90\u7ACB\u4F53\u9634\u5F71",
        en: "crisp overlapping roof shingles and clean eaves shadow"
      }
    };
    function pxEq(a, ax, ay, b, bx, by) {
      if (ax < 0 || ay < 0 || ax >= a.w || ay >= a.h) return false;
      if (bx < 0 || by < 0 || bx >= b.w || by >= b.h) return false;
      const ia = (ay * a.w + ax) * 4;
      const ib = (by * b.w + bx) * 4;
      const aa = a.data[ia + 3] >= 128 ? 255 : 0;
      const ab = b.data[ib + 3] >= 128 ? 255 : 0;
      if (aa !== ab) return false;
      if (aa === 0) return true;
      return a.data[ia] === b.data[ib] && a.data[ia + 1] === b.data[ib + 1] && a.data[ia + 2] === b.data[ib + 2];
    }
    function analyzePixelSignals(img) {
      let opaque = 0;
      let skinTop = 0;
      let eyeContrastTop = 0;
      let metallicPx = 0;
      let foliagePx = 0;
      let brightHighSat = 0;
      let darkOutlinePx = 0;
      const colors = /* @__PURE__ */ new Set();
      const topLimit = Math.floor(img.h * 0.55);
      for (let y = 0; y < img.h; y++) {
        for (let x = 0; x < img.w; x++) {
          const i = (y * img.w + x) * 4;
          if (img.data[i + 3] < 128) continue;
          opaque++;
          const r = img.data[i], g = img.data[i + 1], b = img.data[i + 2];
          colors.add(r << 16 | g << 8 | b);
          const [L, a, bb] = rgbToOklab(r, g, b);
          const chroma = Math.hypot(a, bb);
          if (L < 0.32) darkOutlinePx++;
          if (y < topLimit) {
            if (L > 0.58 && L < 0.94 && r > g && g >= b - 10 && a > 0.01 && bb > 0.02 && bb < 0.16) {
              skinTop++;
            }
            if (L > 0.88 && chroma < 0.05) eyeContrastTop++;
          }
          if (chroma < 0.05 && L > 0.35 && L < 0.85) metallicPx++;
          if (g > r + 15 && g > b + 10) foliagePx++;
          if (chroma > 0.14 && L > 0.55) brightHighSat++;
        }
      }
      const denom = Math.max(1, opaque);
      return {
        opaque,
        uniqueColors: colors.size,
        skinTopRatio: +(skinTop / denom).toFixed(3),
        eyeWhitePx: eyeContrastTop,
        metallicRatio: +(metallicPx / denom).toFixed(3),
        foliageRatio: +(foliagePx / denom).toFixed(3),
        vibrantRatio: +(brightHighSat / denom).toFixed(3),
        darkOutlineRatio: +(darkOutlinePx / denom).toFixed(3),
        fillRatio: +(opaque / Math.max(1, img.w * img.h)).toFixed(3)
      };
    }
    function analyzeWalkMotion(frames, cols, rows) {
      if (!frames || frames.length <= 1 || cols <= 1) {
        return { isAnimated: false, staticRatio: 0, bobRatio: 0, hasHeadBob: false, lrMirrorRatio: 0 };
      }
      const byRC = new Map(frames.map((f) => [`${f.row}:${f.col}`, f.img]));
      let opaqueTot = 0, staticCnt = 0, bobCnt = 0;
      for (let r = 0; r < rows; r++) {
        const refCol = cols === 3 ? 1 : 0;
        const oRef = byRC.get(`${r}:${refCol}`);
        if (!oRef) continue;
        const fw = oRef.w, fh = oRef.h;
        for (let c = 0; c < cols; c++) {
          if (c === refCol) continue;
          const oCur = byRC.get(`${r}:${c}`);
          if (!oCur) continue;
          let m0 = 0, mp = 0, mm = 0;
          for (let y = 0; y < Math.floor(fh * 0.65); y++) {
            for (let x = 0; x < fw; x++) {
              if (oCur.data[(y * fw + x) * 4 + 3] < 128) continue;
              if (pxEq(oCur, x, y, oRef, x, y)) m0++;
              if (pxEq(oCur, x, y, oRef, x, y - 1)) mp++;
              if (pxEq(oCur, x, y, oRef, x, y + 1)) mm++;
            }
          }
          const bestBob = mp > m0 && mp >= mm ? 1 : mm > m0 && mm > mp ? -1 : 0;
          for (let y = 0; y < fh; y++) {
            for (let x = 0; x < fw; x++) {
              if (oCur.data[(y * fw + x) * 4 + 3] < 128) continue;
              opaqueTot++;
              if (pxEq(oCur, x, y, oRef, x, y)) staticCnt++;
              else if (bestBob !== 0 && pxEq(oCur, x, y, oRef, x, y - bestBob)) bobCnt++;
            }
          }
        }
      }
      let lrTot = 0, lrDirect = 0, lrRev = 0;
      if (rows >= 4) {
        for (let c = 0; c < cols; c++) {
          const r1 = byRC.get(`1:${c}`);
          const r3d = byRC.get(`3:${c}`);
          const r3r = byRC.get(`3:${cols - 1 - c}`);
          if (!r1) continue;
          for (let y = 0; y < r1.h; y++) {
            for (let x = 0; x < r1.w; x++) {
              lrTot++;
              if (r3d && pxEq(r1, x, y, r3d, r1.w - 1 - x, y)) lrDirect++;
              if (r3r && pxEq(r1, x, y, r3r, r1.w - 1 - x, y)) lrRev++;
            }
          }
        }
      }
      const staticRatio = +(staticCnt / Math.max(1, opaqueTot)).toFixed(3);
      const bobRatio = +(bobCnt / Math.max(1, opaqueTot)).toFixed(3);
      const lrMirrorRatio = +(Math.max(lrDirect, lrRev) / Math.max(1, lrTot)).toFixed(3);
      return {
        isAnimated: true,
        staticRatio,
        bobRatio,
        hasHeadBob: bobRatio >= 0.2,
        lrMirrorRatio
      };
    }
    function detectPropMaterial(name, sourceFile, signals) {
      const hay = `${name || ""} ${sourceFile || ""}`.toLowerCase();
      for (const [k, def] of Object.entries(PROP_MATERIALS)) {
        if (def.keys.some((kw) => hay.includes(kw))) return { key: k, ...def };
      }
      if (signals.foliageRatio > 0.25) return { key: "foliage", ...PROP_MATERIALS.foliage };
      if (signals.metallicRatio > 0.3) return { key: "stone", ...PROP_MATERIALS.stone };
      return { key: "wood", ...PROP_MATERIALS.wood };
    }
    function detectMonsterSubtype(name, signals) {
      const s = (name || "").toLowerCase();
      if (/史莱姆|粘液|水怪|幽灵|鬼|灵|元素|火球|魔球|电|云|雾|slime|ghost|wisp|elemental/.test(s)) {
        return "monster_slime_elemental";
      }
      if (/战士|卫兵|骑士|祭司|将军|盗贼|法师|忍者|弓手|国王|魔女|魔王|迪奥斯|安多鲁|士兵|knight|guard|mage|soldier|priest/.test(s)) {
        return "monster_humanoid";
      }
      if (/蛾|鸟|蝙蝠|龙|鹰|狼|熊|蛇|虎|狮|虫|蜂|蛛|花|树|藤|守护神|兽|dragon|bat|moth|beast|wolf|plant|flower/.test(s)) {
        return "monster_beast_winged";
      }
      if (signals.skinTopRatio > 0.06 && signals.eyeWhitePx >= 2) {
        return "monster_humanoid";
      }
      if (signals.foliageRatio > 0.28) {
        return "monster_beast_winged";
      }
      return "monster_general";
    }
    function classifyAsset(input = {}) {
      const {
        id = "",
        name = "",
        kind = "single",
        category = "",
        sourceFile = "",
        cols = 1,
        rows = 1,
        frameW = 0,
        frameH = 0,
        image = null,
        frames = null,
        subjectOverride = ""
      } = input;
      const repImg = image || (frames && frames.length ? frames[Math.floor(frames.length / 2)].img : null);
      const fw = frameW || (repImg ? repImg.w : 32);
      const fh = frameH || (repImg ? repImg.h : 32);
      const maxSide = Math.max(fw, fh);
      const sizeClass = maxSide <= 24 ? "tiny" : maxSide <= 40 ? "small" : maxSide <= 72 ? "medium" : "large";
      const signals = repImg ? analyzePixelSignals(repImg) : {
        opaque: 0,
        uniqueColors: 0,
        skinTopRatio: 0,
        eyeWhitePx: 0,
        metallicRatio: 0,
        foliageRatio: 0,
        vibrantRatio: 0,
        darkOutlineRatio: 0,
        fillRatio: 0
      };
      const motion = analyzeWalkMotion(frames, cols, rows);
      let archetype = "monster_general";
      const hay = `${id} ${name} ${sourceFile} ${category}`.toLowerCase();
      if (kind === "tileset" || category === "maps" || /mappic/.test(hay)) {
        archetype = "tileset";
      } else if (kind === "prop" || kind === "props_atlas" || category === "props") {
        archetype = "prop_3d";
      } else if (kind === "walk" || category === "heroes" || category === "npcs") {
        archetype = "chibi_humanoid_walk";
      } else if (category === "hero_fighters" || kind === "fighter" && /fighter_6[0-4]/.test(hay)) {
        archetype = "hero_battle";
      } else if (category === "specials" || /special_/.test(hay)) {
        const aspect = fw / Math.max(1, fh);
        const looksStrip = /横条|竖条|双帧|四帧|动画/.test(name) || aspect >= 2.4 || aspect <= 0.55;
        archetype = looksStrip ? "animated_special" : "large_special";
      } else {
        archetype = detectMonsterSubtype(name, signals);
      }
      const materials = [];
      let hasFace = false;
      let isChibi = false;
      const mustKeep = [];
      const enhance = [];
      const forbid = [
        "no text, no frame, no ground shadow, no outer glow, no blur, no soft anti-aliased fringes",
        "never draw double outlines or shifted ghost edges inside the silhouette"
      ];
      let lockConfig = {
        lockSilhouette: true,
        lockOutline: true,
        optimalAlign: true,
        sameFamilyLock: false,
        regionLock: true,
        regionRadius: 1,
        familyDist: 0.24,
        neighborSwapDist: 0.16,
        shadeColors: 48
      };
      let postProcess = {
        temporalStabilize: false,
        headBobLock: false,
        lrMirrorLock: false
      };
      let subjectEn = subjectOverride || name || id || "retro JRPG sprite";
      if (archetype === "chibi_humanoid_walk") {
        hasFace = true;
        isChibi = true;
        materials.push("skin_face", "eyes", "hair", "cloth_armor");
        subjectEn = subjectOverride || `${name || id} (classic 2.5-head chibi JRPG character walk sprite)`;
        mustKeep.push(
          "exact round chibi head & plump cheek silhouette from the original sprite \u2014 NEVER sharpen or narrow the jaw into a pointy anime V-chin",
          "crisp, unobstructed pixel eyes at the exact original eye coordinates \u2014 never let bangs or dark shadow bleed over the eyes",
          "exact chibi head-to-body ratio, hairstyle volume, outfit colors, and single clean outer dark outline",
          "keep non-moving torso/head/face pixels identical across frames (walk animation only moves limbs and subtle 1px head-bob)"
        );
        enhance.push(
          "layered hair highlights with 2-3 warm tone ramps",
          "soft peach cheek shading without dark outlines inside the face",
          "crisp cloth folds, armor bevels, and boot speculars inside each original color region"
        );
        forbid.push(
          "NO pointy V-shaped chin or narrower head",
          "NO shifting arms or drawing an extra inner dark outline next to sleeves"
        );
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: true,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.24,
          neighborSwapDist: 0.16,
          shadeColors: 48
        };
        postProcess = {
          temporalStabilize: true,
          headBobLock: motion.hasHeadBob || cols === 3,
          lrMirrorLock: motion.lrMirrorRatio >= 0.85 || rows >= 4
        };
      } else if (archetype === "hero_battle") {
        hasFace = true;
        isChibi = sizeClass !== "large";
        materials.push("skin_face", "eyes", "hair", "weapon_armor");
        subjectEn = subjectOverride || `${name || id} (playable hero battle portrait sprite)`;
        mustKeep.push(
          "same character face, hairstyle, outfit palette, and signature weapon as the original hero",
          "round classic JRPG facial proportions \u2014 do NOT distort into a narrow pointy chin",
          "crisp readable eyes and clean single outer dark outline"
        );
        enhance.push(
          "metallic weapon glint, layered armor plates, crisp cape/dress folds, expressive pixel eyes"
        );
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: sizeClass === "tiny" || sizeClass === "small",
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.26,
          neighborSwapDist: 0.17,
          shadeColors: 48
        };
      } else if (archetype === "monster_humanoid") {
        hasFace = signals.skinTopRatio > 0.04;
        materials.push("armor_metal", "cloth", ...hasFace ? ["skin_face"] : []);
        subjectEn = subjectOverride || `${name || id} (humanoid RPG enemy/boss battle sprite)`;
        mustKeep.push(
          "exact stance, weapon/shield geometry, helmet/face proportions, and original color zones",
          "clean readable face/visor and single outer dark outline without double-edge ghosting"
        );
        enhance.push(
          "brushed armor speculars, cloth cloak folds, ornate trim highlights using 2-3 tone ramps of existing colors"
        );
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: maxSide <= 40,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.26,
          neighborSwapDist: 0.18,
          shadeColors: 48
        };
      } else if (archetype === "monster_slime_elemental") {
        materials.push("translucent_gel", "specular_core");
        subjectEn = subjectOverride || `${name || id} (gelatinous/elemental RPG monster sprite)`;
        mustKeep.push(
          "exact silhouette, playful eye/core placement, and original color family"
        );
        enhance.push(
          "glossy translucent gel specular highlights, inner volume depth, crisp pixel-art rim shine (no soft airbrush blur)"
        );
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: maxSide <= 36,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.28,
          neighborSwapDist: 0.18,
          shadeColors: 48
        };
      } else if (archetype === "monster_beast_winged") {
        materials.push(signals.foliageRatio > 0.25 ? "botanical_leaves" : "fur_scales_wings");
        subjectEn = subjectOverride || `${name || id} (fantasy beast/winged/botanical RPG monster sprite)`;
        mustKeep.push(
          "exact wing/limb silhouette, eye placement, and original color zones"
        );
        enhance.push(
          "crisp feather/wing-vein or scale/fur/leaf pixel clusters, distinct claws/fangs highlights, clean tonal depth"
        );
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: maxSide <= 36,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.28,
          neighborSwapDist: 0.18,
          shadeColors: 48
        };
      } else if (archetype === "prop_3d") {
        const mat = detectPropMaterial(name, sourceFile, signals);
        materials.push(mat.key);
        subjectEn = subjectOverride || `${name || id} (HD-2D 3D scene prop: ${mat.label})`;
        mustKeep.push(
          "exact 3D perspective footprint, silhouette contour, and transparent outer bounds",
          "clean single outer dark outline \u2014 never double-outline small props"
        );
        enhance.push(mat.en);
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: true,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.26,
          neighborSwapDist: 0.17,
          shadeColors: 48
        };
      } else if (archetype === "tileset") {
        materials.push("terrain_stone_grass_wood");
        subjectEn = subjectOverride || `${name || id} (16x16 grid RPG map tileset)`;
        mustKeep.push(
          "STRICT 16x16 tile cell boundaries \u2014 zero bleed across cell borders and zero fill into empty transparent cells",
          "seamless tiling edge continuity on grass, dirt, stone floors, water, and walls"
        );
        enhance.push(
          "natural HD-2D terrain texture (cobblestone bevels, subtle grass blades, wood plank seams, crisp water ripples) strictly within each tile"
        );
        forbid.push("NEVER merge adjacent unrelated tiles across grid lines");
        lockConfig = {
          lockSilhouette: true,
          lockOutline: false,
          optimalAlign: false,
          sameFamilyLock: false,
          regionLock: true,
          regionRadius: 0,
          shadeColors: 48
        };
      } else if (archetype === "animated_special") {
        materials.push("event_sprite_animation");
        subjectEn = subjectOverride || `${name || id} (multi-frame event/effect sprite strip)`;
        mustKeep.push(
          "exact frame strip order, per-frame spacing, shared object scale, and consistent base alignment across all frames"
        );
        enhance.push(
          "consistent pixel-art shading and surface detail shared across every frame without frame-to-frame flicker"
        );
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: maxSide <= 48,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.25,
          neighborSwapDist: 0.16,
          shadeColors: 48
        };
        postProcess = { temporalStabilize: true, headBobLock: false, lrMirrorLock: false };
      } else if (archetype === "large_special") {
        materials.push("architecture_vehicle_boss");
        subjectEn = subjectOverride || `${name || id} (large HD-2D statue/airship/giant boss sprite)`;
        mustKeep.push(
          "exact architectural/mechanical/boss geometry, symmetry, and silhouette outline"
        );
        enhance.push(
          "fine carved stonework, wood/metal hull rivets, sail weave, or dramatic boss shading in crisp pixel clusters"
        );
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: false,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.26,
          neighborSwapDist: 0.16,
          shadeColors: 48
        };
      } else {
        materials.push("classic_jrpg_shading");
        subjectEn = subjectOverride || `${name || id} (classic JRPG monster sprite)`;
        mustKeep.push("exact pose, silhouette, facial features, and original palette zones");
        enhance.push("crisp 2-3 tone pixel shading, highlights, and clean surface texture");
        lockConfig = {
          lockSilhouette: true,
          lockOutline: true,
          optimalAlign: true,
          sameFamilyLock: maxSide <= 40,
          regionLock: true,
          regionRadius: 1,
          familyDist: 0.26,
          neighborSwapDist: 0.18,
          shadeColors: 48
        };
      }
      return {
        archetype,
        label: ARCHETYPE_LABELS[archetype] || archetype,
        subject: subjectEn,
        materials,
        features: {
          frameW: fw,
          frameH: fh,
          cols,
          rows,
          sizeClass,
          hasFace,
          isChibi,
          ...motion,
          signals
        },
        promptDirectives: {
          identity: subjectEn,
          mustKeep,
          enhance,
          forbid
        },
        lockConfig,
        postProcess
      };
    }
    function formatPromptDirectives(profile) {
      if (!profile || !profile.promptDirectives) return "";
      const d = profile.promptDirectives;
      const lines = [
        `Identified subject: ${d.identity} [${profile.archetype}].`
      ];
      if (d.mustKeep && d.mustKeep.length) lines.push(`Must preserve: ${d.mustKeep.join("; ")}.`);
      if (d.enhance && d.enhance.length) lines.push(`Target HD-2D detail: ${d.enhance.join("; ")}.`);
      if (d.forbid && d.forbid.length) lines.push(`Strictly avoid: ${d.forbid.join("; ")}.`);
      return lines.join("\n");
    }
    module2.exports = {
      ARCHETYPE_LABELS,
      classifyAsset,
      formatPromptDirectives
    };
  }
});

// src/stabilize.js
var require_stabilize = __commonJS({
  "src/stabilize.js"(exports2, module2) {
    "use strict";
    function pxEq(a, ax, ay, b, bx, by) {
      if (ax < 0 || ay < 0 || ax >= a.w || ay >= a.h) return false;
      if (bx < 0 || by < 0 || bx >= b.w || by >= b.h) return false;
      const ia = (ay * a.w + ax) * 4;
      const ib = (by * b.w + bx) * 4;
      const aa = a.data[ia + 3] >= 128 ? 255 : 0;
      const ab = b.data[ib + 3] >= 128 ? 255 : 0;
      if (aa !== ab) return false;
      if (aa === 0) return true;
      return a.data[ia] === b.data[ib] && a.data[ia + 1] === b.data[ib + 1] && a.data[ia + 2] === b.data[ib + 2];
    }
    function isOpaque(im, x, y) {
      if (x < 0 || y < 0 || x >= im.w || y >= im.h) return false;
      return im.data[(y * im.w + x) * 4 + 3] >= 128;
    }
    function neighborMatchCount(origA, ax, ay, origB, bx, by, flipX = false) {
      let cnt = 0;
      for (const [ox, oy] of [[-1, 0], [1, 0], [0, -1], [0, 1]]) {
        const bx2 = flipX ? bx - ox : bx + ox;
        if (pxEq(origA, ax + ox, ay + oy, origB, bx2, by + oy)) cnt++;
      }
      return cnt;
    }
    function getEdgeGuard(origC, cx, cy, origRef, rx, ry, flipX = false) {
      const dirs = [["left", -1, 0], ["right", 1, 0], ["top", 0, -1], ["bottom", 0, 1]];
      let any = false;
      const g = { left: false, right: false, top: false, bottom: false };
      for (const [k, ox, oy] of dirs) {
        const cOp = isOpaque(origC, cx + ox, cy + oy);
        const rOx = flipX ? -ox : ox;
        const rOp = isOpaque(origRef, rx + rOx, ry + oy);
        if (!cOp && rOp) {
          g[k] = true;
          any = true;
        }
      }
      return any ? g : null;
    }
    function copyBlock(dst, dx, dy, src, sx, sy, scale, flipX = false, edgeGuard = null) {
      for (let py = 0; py < scale; py++) {
        for (let px = 0; px < scale; px++) {
          if (edgeGuard) {
            if (edgeGuard.left && px === 0) continue;
            if (edgeGuard.right && px === scale - 1) continue;
            if (edgeGuard.top && py === 0) continue;
            if (edgeGuard.bottom && py === scale - 1) continue;
          }
          const spx = flipX ? scale - 1 - px : px;
          const si = ((sy * scale + py) * src.w + (sx * scale + spx)) * 4;
          const di = ((dy * scale + py) * dst.w + (dx * scale + px)) * 4;
          dst.data[di] = src.data[si];
          dst.data[di + 1] = src.data[si + 1];
          dst.data[di + 2] = src.data[si + 2];
          dst.data[di + 3] = src.data[si + 3];
        }
      }
    }
    function stabilizeFramesGrid(origGrid, hdGrid, opts = {}) {
      const cols = opts.cols || 1;
      const rows = opts.rows || 1;
      const scale = opts.scale || 2;
      const headBobLock = opts.headBobLock !== false;
      const lrMirrorLock = opts.lrMirrorLock !== false;
      const scoreFn = opts.scoreFn || (() => 0);
      for (let r = 0; r < rows; r++) {
        if (!origGrid[r] || !hdGrid[r]) continue;
        let refCol = cols === 3 ? 1 : 0;
        if (cols === 2 && scoreFn(r, 1) > scoreFn(r, 0) + 0.03) refCol = 1;
        const oRef = origGrid[r][refCol];
        const hRef = hdGrid[r][refCol];
        if (!oRef || !hRef) continue;
        const fw = oRef.w, fh = oRef.h;
        const topLimit = Math.floor(fh * 0.65);
        for (let c = 0; c < cols; c++) {
          if (c === refCol) continue;
          const oCur = origGrid[r][c], hCur = hdGrid[r][c];
          if (!oCur || !hCur) continue;
          let headBob = 0;
          if (headBobLock) {
            let m0 = 0, mp = 0, mm = 0, opTop = 0;
            for (let y = 0; y < topLimit; y++) {
              for (let x = 0; x < fw; x++) {
                if (!isOpaque(oCur, x, y)) continue;
                opTop++;
                if (pxEq(oCur, x, y, oRef, x, y)) m0++;
                if (pxEq(oCur, x, y, oRef, x, y - 1)) mp++;
                if (pxEq(oCur, x, y, oRef, x, y + 1)) mm++;
              }
            }
            if (opTop > 0) {
              if (mp > m0 && mp >= mm && mp / opTop >= 0.55) headBob = 1;
              else if (mm > m0 && mm > mp && mm / opTop >= 0.55) headBob = -1;
            }
          }
          for (let y = 0; y < fh; y++) {
            for (let x = 0; x < fw; x++) {
              if (!isOpaque(oCur, x, y)) continue;
              const match0 = pxEq(oCur, x, y, oRef, x, y);
              const n0 = match0 ? neighborMatchCount(oCur, x, y, oRef, x, y) : -1;
              const matchBob = headBob !== 0 && pxEq(oCur, x, y, oRef, x, y - headBob);
              const nBob = matchBob ? neighborMatchCount(oCur, x, y, oRef, x, y - headBob) : -1;
              if (matchBob && (!match0 || nBob > n0 || y < topLimit && nBob >= 2)) {
                const eg = getEdgeGuard(oCur, x, y, oRef, x, y - headBob, false);
                copyBlock(hCur, x, y, hRef, x, y - headBob, scale, false, eg);
              } else if (match0) {
                const eg = getEdgeGuard(oCur, x, y, oRef, x, y, false);
                copyBlock(hCur, x, y, hRef, x, y, scale, false, eg);
              }
            }
          }
        }
        if (cols === 3 && (r === 0 || r === 2) && origGrid[r][0] && origGrid[r][2] && hdGrid[r][0] && hdGrid[r][2]) {
          const o0 = origGrid[r][0], o2 = origGrid[r][2];
          let tot = 0, same = 0;
          for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
            if (!isOpaque(o0, x, y) && !isOpaque(o2, fw - 1 - x, y)) continue;
            tot++;
            if (pxEq(o0, x, y, o2, fw - 1 - x, y)) same++;
          }
          if (tot > 0 && same / tot >= 0.72) {
            const srcC = scoreFn(r, 0) >= scoreFn(r, 2) ? 0 : 2;
            const dstC = srcC === 0 ? 2 : 0;
            const oSrc = origGrid[r][srcC], hSrc = hdGrid[r][srcC];
            const oDst = origGrid[r][dstC], hDst = hdGrid[r][dstC];
            for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
              if (!isOpaque(oDst, x, y)) continue;
              if (pxEq(oDst, x, y, oRef, x, y)) continue;
              if (pxEq(oDst, x, y, oRef, x, y - 1) || pxEq(oDst, x, y, oRef, x, y + 1)) continue;
              const mx = fw - 1 - x;
              if (pxEq(oDst, x, y, oSrc, mx, y)) {
                const eg = getEdgeGuard(oDst, x, y, oSrc, mx, y, true);
                copyBlock(hDst, x, y, hSrc, mx, y, scale, true, eg);
              }
            }
          }
        }
      }
      if (lrMirrorLock && rows >= 4 && origGrid[1] && origGrid[3] && hdGrid[1] && hdGrid[3]) {
        let directSame = 0, revSame = 0, totalPx = 0;
        for (let c = 0; c < cols; c++) {
          const a = origGrid[1][c], b1 = origGrid[3][c], b2 = origGrid[3][cols - 1 - c];
          if (!a) continue;
          for (let y = 0; y < a.h; y++) for (let x = 0; x < a.w; x++) {
            totalPx++;
            if (b1 && pxEq(a, x, y, b1, a.w - 1 - x, y)) directSame++;
            if (b2 && pxEq(a, x, y, b2, a.w - 1 - x, y)) revSame++;
          }
        }
        const useRev = revSame > directSame;
        if (Math.max(directSame, revSame) / Math.max(1, totalPx) >= 0.85) {
          let s1 = 0, s3 = 0;
          for (let c = 0; c < cols; c++) {
            s1 += scoreFn(1, c);
            s3 += scoreFn(3, c);
          }
          const srcRow = s1 >= s3 ? 1 : 3;
          const dstRow = srcRow === 1 ? 3 : 1;
          for (let c = 0; c < cols; c++) {
            const sc = useRev ? cols - 1 - c : c;
            const oSrc = origGrid[srcRow][sc], hSrc = hdGrid[srcRow][sc];
            const oDst = origGrid[dstRow][c], hDst = hdGrid[dstRow][c];
            if (!oSrc || !hSrc || !oDst || !hDst) continue;
            for (let y = 0; y < oDst.h; y++) for (let x = 0; x < oDst.w; x++) {
              if (!isOpaque(oDst, x, y)) continue;
              const mx = oDst.w - 1 - x;
              if (pxEq(oDst, x, y, oSrc, mx, y)) {
                const eg = getEdgeGuard(oDst, x, y, oSrc, mx, y, true);
                copyBlock(hDst, x, y, hSrc, mx, y, scale, true, eg);
              }
            }
          }
        }
      }
    }
    module2.exports = { stabilizeFramesGrid };
  }
});

// src/board.js
var require_board = __commonJS({
  "src/board.js"(exports2, module2) {
    "use strict";
    var fs2 = require("node:fs");
    var path2 = require("node:path");
    var I = require_image();
    var COLS = [
      { key: "orig", title: "\u539F\u56FE" },
      { key: "base", title: "2 \u500D\u5E95\u7A3F" },
      { key: "ai", title: "AI \u7A3F" },
      { key: "hd", title: "\u9AD8\u6E05\u6210\u54C1" },
      { key: "diff", title: "\u53E0\u56FE\u68C0\u67E5" }
    ];
    var METRIC_LABELS = {
      silhouette: "\u8F6E\u5ED3\u91CD\u5408",
      colorMatch: "\u989C\u8272\u543B\u5408",
      colorBalance: "\u8272\u7CFB\u5360\u6BD4",
      palette: "\u8272\u677F\u5408\u89C4",
      detail: "\u65B0\u589E\u7EC6\u8282"
    };
    var STAGE_LABELS = {
      key_pending: "\u7B49\u5F85\u751F\u6210\u5B9A\u7A3F\u5E27",
      key_review: "\u5B9A\u7A3F\u5E27\u5F85\u4F60\u786E\u8BA4\u753B\u98CE",
      frames_pending: "\u753B\u98CE\u5DF2\u5B9A\uFF0C\u5F85\u751F\u6210\u5176\u4F59\u5E27",
      review: "\u5168\u90E8\u5E27\u5F85\u9A8C\u6536",
      approved: "\u5DF2\u5168\u90E8\u901A\u8FC7\uFF0C\u5F85\u63A5\u5165\u6E38\u620F",
      published: "\u5DF2\u63A5\u5165\u6E38\u620F"
    };
    var REVIEW_LABELS = { approved: "\u5DF2\u901A\u8FC7", rejected: "\u5DF2\u9000\u56DE", pending: "\u5F85\u9A8C\u6536" };
    function cellSize(job) {
      const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
      const k = Math.max(1, Math.floor(Math.min(240 / fw, 300 / fh)));
      return { w: fw * k, h: fh * k, k };
    }
    function fitInto(img, w, h) {
      const s = Math.min(w / img.w, h / img.h);
      const tw = Math.max(1, Math.round(img.w * s)), th = Math.max(1, Math.round(img.h * s));
      const out = I.create(tw, th);
      for (let y = 0; y < th; y++) for (let x = 0; x < tw; x++) {
        const sx = Math.min(img.w - 1, Math.floor(x / s)), sy = Math.min(img.h - 1, Math.floor(y / s));
        const si = I.idx(img, sx, sy), di = I.idx(out, x, y);
        out.data[di] = img.data[si];
        out.data[di + 1] = img.data[si + 1];
        out.data[di + 2] = img.data[si + 2];
        out.data[di + 3] = img.data[si + 3];
      }
      return out;
    }
    function assets(root, cfg, helpers, jobIds) {
      const out = [];
      for (const id of jobIds) {
        const job = helpers.loadJob(root, cfg, id);
        const dir = helpers.jobDir(root, cfg, job.id);
        const cell = cellSize(job);
        const gap = 8;
        const comp = I.fill(I.create(COLS.length * (cell.w + gap), job.frames.length * (cell.h + gap)), [58, 61, 74, 255]);
        const cells = {};
        job.frames.forEach((f, row) => {
          cells[f.id] = {};
          COLS.forEach((c, col) => {
            const x = col * (cell.w + gap), y = row * (cell.h + gap);
            let file2 = path2.join(dir, c.key === "diff" ? "shrunk" : c.key, `${f.id}.png`);
            if (c.key === "diff") file2 = path2.join(dir, "review", `${f.id}_diff.png`);
            if (!fs2.existsSync(file2)) return;
            let img = I.readImage(file2);
            if (c.key === "orig") img = I.scaleNearest(img, cell.k * job.scale);
            else if (c.key === "base" || c.key === "hd") img = I.scaleNearest(img, cell.k);
            else if (c.key === "diff") img = fitInto(img, cell.w, cell.h);
            else if (c.key === "ai") img = fitInto(img, cell.w, cell.h);
            const ox = x + Math.floor((cell.w - img.w) / 2), oy = y + Math.floor((cell.h - img.h) / 2);
            I.blit(comp, img, ox, oy, true);
            cells[f.id][c.key] = { x, y };
          });
        });
        const file = path2.join(dir, "review", "board.png");
        I.writePng(file, comp);
        fs2.writeFileSync(path2.join(dir, "review", "board.json"), JSON.stringify({ cell, gap, cells }, null, 2));
        out.push({ job: job.id, file, size: `${comp.w}x${comp.h}` });
      }
      return out;
    }
    var esc = (s) => String(s ?? "").replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
    function frameLabel(src, f) {
      const r = (src.rowLabels || [])[f.row], c = (src.colLabels || [])[f.col];
      if (r || c) return [r, c].filter(Boolean).join(" \xB7 ");
      return f.id;
    }
    var FONT = "system-ui, -apple-system, 'PingFang SC', 'Microsoft YaHei', 'Noto Sans SC', sans-serif";
    var COLORS = { ink: "#1d2230", sub: "#4a5265", line: "#d7dbe4", card: "#ffffff", ground: "#f3f4f7", pass: "#1f7a3d", fail: "#b3261e", key: "#8a4b00", stage: "#2a4fa8", imgBg: "#3a3d4a" };
    function metricHtml(qa) {
      if (!qa) return `<p style="margin: 0; font-size: 14px; color: ${COLORS.sub}">\u8FD8\u6CA1\u6709\u9AD8\u6E05\u7A3F</p>`;
      const rows = Object.entries(METRIC_LABELS).map(([k, label]) => {
        const v = qa.metrics[k];
        const failed = (qa.failed || []).includes(k);
        const color = k === "detail" ? COLORS.ink : failed ? COLORS.fail : COLORS.pass;
        const mark = k === "detail" ? "" : failed ? " \u4E0D\u8FBE\u6807" : "";
        return `<div style="display: flex; justify-content: space-between; gap: 12px; font-size: 14px"><span style="color: ${COLORS.sub}">${label}</span><span style="color: ${color}; font-weight: 600">${(v * 100).toFixed(1)}%${mark}</span></div>`;
      }).join("\n");
      const verdict = qa.pass ? `<p style="margin: 0 0 6px; font-size: 15px; font-weight: 700; color: ${COLORS.pass}">\u81EA\u52A8\u9A8C\u6536\u901A\u8FC7</p>` : `<p style="margin: 0 0 6px; font-size: 15px; font-weight: 700; color: ${COLORS.fail}">\u81EA\u52A8\u9A8C\u6536\u672A\u901A\u8FC7</p>`;
      return verdict + rows;
    }
    function artboard({ title, width, height, body }) {
      return `<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<title>${esc(title)}</title>
<script src="./support.js"></script>
</head>
<body>
<x-dc>
<helmet>
<style>
body{margin:0}
a{color:#2a4fa8}a:hover{color:#1d3a80}
</style>
</helmet>
<div style="width: ${width}px; height: ${height}px; box-sizing: border-box; padding: 40px; display: flex; flex-direction: column; gap: 24px; background: ${COLORS.ground}; font-family: ${FONT}; color: ${COLORS.ink}">
${body}
</div>
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{"$preview":{"width":${width},"height":${height}}}'>
class Component extends DCLogic {
renderVals() {
return {};
}
}
</script>
</body>
</html>
`;
    }
    function jobArtboard(root, cfg, helpers, job, blob) {
      const meta = JSON.parse(fs2.readFileSync(path2.join(helpers.jobDir(root, cfg, job.id), "review", "board.json"), "utf8"));
      const src = cfg.sources.find((s) => s.kind === job.kind) || {};
      const { cell } = meta;
      const labelW = 150, metricW = 250, gap = 16;
      const width = 40 * 2 + labelW + COLS.length * (cell.w + gap) + metricW;
      const rowH = cell.h + 24;
      const headerH = 210;
      const height = 40 * 2 + headerH + 44 + job.frames.length * (rowH + 16) + 20;
      const head = COLS.map((c) => `<div style="width: ${cell.w}px; flex: none; font-size: 15px; font-weight: 600; color: ${COLORS.sub}; text-align: center">${c.title}</div>`).join("\n");
      const rows = job.frames.map((f) => {
        const cells = COLS.map((c) => {
          const pos = meta.cells[f.id] && meta.cells[f.id][c.key];
          if (!pos) return `<div style="width: ${cell.w}px; height: ${cell.h}px; flex: none; border-radius: 6px; background: ${COLORS.line}; display: flex; align-items: center; justify-content: center; font-size: 13px; color: ${COLORS.sub}">\u5F85\u751F\u6210</div>`;
          return `<img src="${blob}" alt="${esc(job.name)} ${esc(frameLabel(src, f))} ${c.title}" style="width: ${cell.w}px; height: ${cell.h}px; flex: none; object-fit: none; object-position: -${pos.x}px -${pos.y}px; image-rendering: pixelated; border-radius: 6px; background: ${COLORS.imgBg}">`;
        }).join("\n");
        const isKey = f.id === job.keyFrame;
        const review = REVIEW_LABELS[f.review || "pending"] || "\u5F85\u9A8C\u6536";
        const reviewColor = f.review === "approved" ? COLORS.pass : f.review === "rejected" ? COLORS.fail : COLORS.sub;
        return `<div style="display: flex; gap: ${gap}px; align-items: flex-start; padding: 12px; border-radius: 10px; background: ${COLORS.card}; border: 1px solid ${isKey ? "#d9a441" : COLORS.line}">
<div style="width: ${labelW - 12}px; flex: none; display: flex; flex-direction: column; gap: 6px">
<p style="margin: 0; font-size: 17px; font-weight: 700">${esc(frameLabel(src, f))}</p>
<p style="margin: 0; font-size: 13px; color: ${COLORS.sub}">\u5E27 ${f.id}</p>
${isKey ? `<p style="margin: 0; font-size: 13px; font-weight: 700; color: ${COLORS.key}">\u5B9A\u7A3F\u5E27</p>` : ""}
<p style="margin: 0; font-size: 13px; font-weight: 600; color: ${reviewColor}">${review}</p>
${f.note ? `<p style="margin: 0; font-size: 12px; color: ${COLORS.sub}">\u5907\u6CE8\uFF1A${esc(f.note)}</p>` : ""}
</div>
${cells}
<div style="width: ${metricW - 24}px; flex: none; display: flex; flex-direction: column; gap: 6px">
${metricHtml(f.qa)}
</div>
</div>`;
      }).join("\n");
      const done = job.frames.filter((f) => f.qa).length;
      const body = `<div style="height: ${headerH}px; display: flex; flex-direction: column; gap: 10px">
<p style="margin: 0; font-size: 15px; color: ${COLORS.sub}">${esc(job.label)} \xB7 ${esc(job.id)} \xB7 \u539F\u56FE ${job.source.frameW}\xD7${job.source.frameH} \u2192 \u9AD8\u6E05 ${job.source.frameW * job.scale}\xD7${job.source.frameH * job.scale}</p>
<h1 style="margin: 0; font-size: 40px; line-height: 1.15">${esc(job.name)}</h1>
<p style="margin: 0; font-size: 18px; font-weight: 700; color: ${COLORS.stage}">${esc(STAGE_LABELS[job.stage] || job.stage)}</p>
<p style="margin: 0; font-size: 15px; color: ${COLORS.sub}">\u5DF2\u51FA\u9AD8\u6E05\u7A3F ${done} / ${job.frames.length} \u5E27 \xB7 \u53E0\u56FE\u68C0\u67E5\uFF1A\u7070\u8272\uFF1D\u4E0E\u539F\u56FE\u4E00\u81F4\uFF0C\u9EC4\u8272\uFF1D\u989C\u8272\u504F\u4E86\uFF0C\u7EA2\u8272\uFF1D\u8F6E\u5ED3\u53D8\u4E86</p>
<p style="margin: 0; font-size: 15px; color: ${COLORS.ink}">\u9A8C\u6536\u65B9\u6CD5\uFF1A\u6309 C \u70B9\u5728\u67D0\u4E00\u5E27\u4E0A\u7559\u8BC4\u8BBA\uFF0C\u5199\u300C\u901A\u8FC7\u300D\u6216\u300C\u9000\u56DE\uFF1A\u539F\u56E0\u300D\uFF0C\u7136\u540E\u70B9 Send to Cindy\u3002</p>
</div>
<div style="display: flex; gap: ${gap}px; padding: 0 12px"><div style="width: ${labelW - 12}px; flex: none"></div>${head}</div>
${rows}`;
      return { html: artboard({ title: job.name, width, height, body }), width, height };
    }
    function mainArtboard(cfg, jobs) {
      const width = 1200;
      const items = jobs.map((j) => {
        const done = j.frames.filter((f) => f.qa).length;
        const approved = j.frames.filter((f) => f.review === "approved").length;
        return `<div style="display: flex; justify-content: space-between; align-items: center; gap: 16px; padding: 18px 22px; border-radius: 10px; background: ${COLORS.card}; border: 1px solid ${COLORS.line}">
<div style="display: flex; flex-direction: column; gap: 4px"><p style="margin: 0; font-size: 22px; font-weight: 700">${esc(j.name)}</p><p style="margin: 0; font-size: 14px; color: ${COLORS.sub}">${esc(j.label)} \xB7 ${esc(j.id)}</p></div>
<div style="display: flex; flex-direction: column; gap: 4px; align-items: flex-end"><p style="margin: 0; font-size: 16px; font-weight: 700; color: ${COLORS.stage}">${esc(STAGE_LABELS[j.stage] || j.stage)}</p><p style="margin: 0; font-size: 14px; color: ${COLORS.sub}">\u9AD8\u6E05\u7A3F ${done}/${j.frames.length} \xB7 \u5DF2\u901A\u8FC7 ${approved}/${j.frames.length}</p></div>
</div>`;
      }).join("\n");
      const height = 40 * 2 + 260 + jobs.length * 100;
      const body = `<div style="display: flex; flex-direction: column; gap: 10px">
<h1 style="margin: 0; font-size: 44px">${esc(cfg.project || "\u50CF\u7D20\u9AD8\u6E05\u5316")} \xB7 \u9A8C\u6536\u770B\u677F</h1>
<p style="margin: 0; font-size: 17px; color: ${COLORS.sub}">\u6D41\u7A0B\uFF1A\u539F\u56FE \u2192 2 \u500D\u5E95\u7A3F\uFF08MMPX\uFF0C\u53EA\u7528\u539F\u6709\u989C\u8272\uFF09\u2192 AI \u52A0\u7EC6\u8282 \u2192 \u5BF9\u9F50\u50CF\u7D20\u7F51\u683C\u3001\u6309\u533A\u57DF\u9501\u56DE\u539F\u7248\u989C\u8272 \u2192 \u81EA\u52A8\u9A8C\u6536 \u2192 \u4F60\u5728\u8FD9\u91CC\u786E\u8BA4 \u2192 \u63A5\u5165\u6E38\u620F</p>
<p style="margin: 0; font-size: 17px; color: ${COLORS.ink}">\u53F3\u4FA7\u6BCF\u5757\u753B\u677F\u662F\u4E00\u4E2A\u89D2\u8272\u3002\u6309 C \u70B9\u5728\u67D0\u4E00\u5E27\u4E0A\u7559\u8BC4\u8BBA\uFF0C\u5199\u300C\u901A\u8FC7\u300D\u6216\u300C\u9000\u56DE\uFF1A\u539F\u56E0\u300D\uFF0C\u7136\u540E\u70B9 Send to Cindy\u3002</p>
</div>
${items}`;
      return { html: artboard({ title: "\u9A8C\u6536\u603B\u89C8", width, height, body }), width, height };
    }
    function write(root, cfg, helpers, artifactRoot, blobs) {
      const projectDir = path2.join(artifactRoot, "project");
      fs2.mkdirSync(projectDir, { recursive: true });
      const indexFile = path2.join(projectDir, "canvas.json");
      const index = fs2.existsSync(indexFile) ? JSON.parse(fs2.readFileSync(indexFile, "utf8")) : {
        v: 3,
        createdOnFiles: { v: 1, at: (/* @__PURE__ */ new Date()).toISOString() },
        title: "\u50CF\u7D20\u9AD8\u6E05\u5316\u9A8C\u6536\u770B\u677F",
        launch: { view: "canvas" },
        pages: [],
        boards: {},
        order: [],
        notes: {},
        designSystems: []
      };
      const jobs = Object.keys(blobs).map((id) => helpers.loadJob(root, cfg, id));
      const allIds = new Set(Object.keys(index.boards || {}).filter((k) => k !== "Main.dc.html").map((k) => k.replace(/\.dc\.html$/, "")));
      for (const id of Object.keys(blobs)) allIds.add(id);
      const listed = [...allIds].filter((id) => fs2.existsSync(path2.join(helpers.jobDir(root, cfg, id), "job.json"))).map((id) => helpers.loadJob(root, cfg, id));
      const main = mainArtboard(cfg, listed);
      fs2.writeFileSync(path2.join(projectDir, "Main.dc.html"), main.html);
      index.boards = index.boards || {};
      index.boards["Main.dc.html"] = { ...index.boards["Main.dc.html"] || {}, x: 0, y: 0, w: main.width, h: main.height, title: "\u9A8C\u6536\u603B\u89C8" };
      let x = main.width + 80;
      const order = ["Main.dc.html"];
      for (const j of listed) {
        const name = `${j.id}.dc.html`;
        if (blobs[j.id]) {
          const ab = jobArtboard(root, cfg, helpers, j, blobs[j.id]);
          fs2.writeFileSync(path2.join(projectDir, name), ab.html);
          index.boards[name] = { ...index.boards[name] || {}, w: ab.width, h: ab.height, title: `${j.name} \xB7 ${j.label}` };
        }
        const b = index.boards[name];
        if (b) {
          b.x = x;
          b.y = 0;
          x += b.w + 80;
          order.push(name);
        }
      }
      index.order = order;
      fs2.writeFileSync(indexFile, JSON.stringify(index, null, 2));
      return { artifactRoot, boards: order, updated: jobs.map((j) => j.id) };
    }
    module2.exports = { assets, write };
  }
});

// src/pipeline.js
var require_pipeline = __commonJS({
  "src/pipeline.js"(exports2, module2) {
    "use strict";
    var fs2 = require("node:fs");
    var path2 = require("node:path");
    var I = require_image();
    var { upscale } = require_mmpx();
    var P = require_palette();
    var { cleanupFrame } = require_cleanup();
    var { measure } = require_qa();
    var { hex } = require_color();
    var { classifyAsset, formatPromptDirectives } = require_classify();
    var { stabilizeFramesGrid } = require_stabilize();
    var CONFIG_FILE = "pixel-hd.config.json";
    var PipelineError = class extends Error {
      constructor(code, message) {
        super(message);
        this.code = code;
      }
    };
    function loadConfig(root) {
      const file = path2.join(root, CONFIG_FILE);
      if (!fs2.existsSync(file)) {
        throw new PipelineError("CONFIG_MISSING", `\u5DE5\u7A0B\u6839\u76EE\u5F55\u7F3A\u5C11 ${CONFIG_FILE}\u3002\u5148\u7528 init_project \u751F\u6210\uFF0C\u6216\u624B\u52A8\u521B\u5EFA\u540E\u518D\u8BD5\u3002`);
      }
      const cfg = JSON.parse(fs2.readFileSync(file, "utf8"));
      cfg.scale = cfg.scale || 2;
      cfg.workDir = cfg.workDir || "art-hd";
      if (!Array.isArray(cfg.sources) || !cfg.sources.length) throw new PipelineError("CONFIG_INVALID", `${CONFIG_FILE} \u91CC sources \u4E0D\u80FD\u4E3A\u7A7A`);
      return cfg;
    }
    function readJson(file) {
      return JSON.parse(fs2.readFileSync(file, "utf8"));
    }
    function actorList(data) {
      if (Array.isArray(data)) return data;
      return data.actors || data.items || [];
    }
    function loadActors(root, cfg) {
      const files = cfg.actors && cfg.actors.files || [];
      if (!files.length) return [];
      return actorList(readJson(path2.join(root, files[0])));
    }
    function fmt(template, vars) {
      return template.replace(/\{(\w+)\}/g, (m, k) => vars[k] !== void 0 && vars[k] !== null ? String(vars[k]) : m);
    }
    function sourceMatches(src, actor, cfg) {
      const playField = cfg.actors && cfg.actors.playableField || "isPlayable";
      if (src.when === "playable") return !!actor[playField];
      if (src.when === "enemy") return !actor[playField];
      return true;
    }
    function sourceVarField(src) {
      const m = /\{(\w+)\}/.exec(src.file);
      return m ? m[1] : null;
    }
    function resolve(root, cfg, query, kind) {
      const actors = loadActors(root, cfg);
      const q = String(query).trim();
      const direct = /^([a-z]+)_(\d+)$/.exec(q);
      const results = [];
      for (const src of cfg.sources) {
        if (kind && src.kind !== kind) continue;
        const field = sourceVarField(src);
        let matched = [];
        if (direct && direct[1] === src.kind) {
          matched = actors.filter((a) => String(a[field]) === direct[2] && sourceMatches(src, a, cfg));
          if (!matched.length) matched = [{ [field]: Number(direct[2]), name: q, id: null }];
        } else {
          matched = actors.filter((a) => (String(a.id) === q || a.name === q) && sourceMatches(src, a, cfg));
        }
        for (const a of matched) {
          const sid = a[field];
          if (sid === void 0 || sid === null || sid === 0 || sid === "") continue;
          const rel2 = fmt(src.file, a);
          if (!fs2.existsSync(path2.join(root, rel2))) continue;
          const id = `${src.kind}_${sid}`;
          if (results.some((r) => r.id === id)) continue;
          const sharing = actors.filter((b) => String(b[field]) === String(sid) && sourceMatches(src, b, cfg));
          results.push({ id, kind: src.kind, sourceId: sid, file: rel2, src, actors: sharing.map((b) => ({ id: b.id, name: b.name })) });
        }
      }
      if (!results.length) {
        throw new PipelineError("TARGET_NOT_FOUND", `\u627E\u4E0D\u5230\u300C${q}\u300D\u5BF9\u5E94\u7684\u539F\u7248\u56FE\u7247\u3002\u53EF\u4EE5\u4F20\u89D2\u8272\u540D\u3001\u89D2\u8272 id\uFF0C\u6216 walk_1 / battle_13 \u8FD9\u6837\u7684\u56FE\u7247\u7F16\u53F7\u3002`);
      }
      return results;
    }
    function jobDir(root, cfg, id) {
      return path2.join(root, cfg.workDir, id);
    }
    function rel(root, p) {
      return path2.relative(root, p).split(path2.sep).join("/");
    }
    var frameId = (r, c) => `r${r}c${c}`;
    function loadJob(root, cfg, id) {
      const file = path2.join(jobDir(root, cfg, id), "job.json");
      if (!fs2.existsSync(file)) throw new PipelineError("JOB_NOT_FOUND", `\u8FD8\u6CA1\u6709\u4EFB\u52A1 ${id}\uFF0C\u5148\u8C03\u7528 start \u5EFA\u4EFB\u52A1\u3002`);
      return readJson(file);
    }
    function saveJob(root, cfg, job) {
      job.updatedAt = (/* @__PURE__ */ new Date()).toISOString();
      const file = path2.join(jobDir(root, cfg, job.id), "job.json");
      fs2.mkdirSync(path2.dirname(file), { recursive: true });
      fs2.writeFileSync(file, JSON.stringify(job, null, 2));
    }
    function framePath(root, cfg, job, layer, fid) {
      return path2.join(jobDir(root, cfg, job.id), layer, `${fid}.png`);
    }
    function loadPalette(root, cfg, job) {
      return P.fromJson(readJson(path2.join(jobDir(root, cfg, job.id), "palette.json")));
    }
    function start(root, query, opts = {}) {
      const cfg = loadConfig(root);
      const targets = resolve(root, cfg, query, opts.kind);
      const jobs = [];
      for (const t of targets) {
        const dir = jobDir(root, cfg, t.id);
        if (fs2.existsSync(path2.join(dir, "job.json")) && !opts.reset) {
          jobs.push(summary(root, cfg, loadJob(root, cfg, t.id), "\u5DF2\u5B58\u5728\uFF0C\u6CBF\u7528\u539F\u4EFB\u52A1\uFF08\u4F20 reset:true \u53EF\u91CD\u5EFA\uFF09"));
          continue;
        }
        if (opts.reset) fs2.rmSync(dir, { recursive: true, force: true });
        const sheet = I.binarizeAlpha(I.readImage(path2.join(root, t.file)));
        let cols = t.src.cols || 1, rows = t.src.rows || 1;
        if (sheet.w % cols && sheet.h % rows === 0) {
          const fhGuess = sheet.h / rows;
          const fwGuess = t.src.frameW || (fhGuess === 24 ? 16 : 0);
          if (fwGuess && sheet.w % fwGuess === 0) cols = sheet.w / fwGuess;
        }
        if (sheet.w % cols || sheet.h % rows) {
          throw new PipelineError("SHEET_GRID", `${t.file} \u662F ${sheet.w}\xD7${sheet.h}\uFF0C\u4E0D\u80FD\u6574\u9664 ${cols} \u5217 \xD7 ${rows} \u884C\uFF0C\u8BF7\u68C0\u67E5\u914D\u7F6E\u3002`);
        }
        const fw = sheet.w / cols, fh = sheet.h / rows;
        const frames = [];
        const origs = [];
        const origGrid = [];
        for (let r = 0; r < rows; r++) {
          for (let c = 0; c < cols; c++) {
            const fid = frameId(r, c);
            const orig = I.crop(sheet, c * fw, r * fh, fw, fh);
            if (!I.bbox(orig)) continue;
            origs.push(orig);
            origGrid.push({ row: r, col: c, id: fid, img: orig });
            I.writePng(path2.join(dir, "orig", `${fid}.png`), orig);
            I.writePng(path2.join(dir, "base", `${fid}.png`), upscale(orig, cfg.scale));
            frames.push({ id: fid, row: r, col: c, status: "base", attempts: 0 });
          }
        }
        const jobName = t.actors.map((a) => a.name).filter(Boolean).join(" / ") || t.id;
        const profile = classifyAsset({
          id: t.id,
          name: jobName,
          kind: t.kind,
          sourceFile: t.file,
          cols,
          rows,
          frameW: fw,
          frameH: fh,
          image: origGrid.length === 1 ? origGrid[0].img : null,
          frames: origGrid,
          subjectOverride: opts.subject || ""
        });
        const palOpts = { ...cfg.palette || {}, shadeColors: profile.lockConfig.shadeColors || 48 };
        const palette = P.buildLockedPalette(origs, palOpts);
        fs2.writeFileSync(path2.join(dir, "palette.json"), JSON.stringify(P.toJson(palette), null, 2));
        const key = t.src.keyFrame || [0, 0];
        const keyId = frames.some((f) => f.id === frameId(key[0], key[1])) ? frameId(key[0], key[1]) : frames[0].id;
        const job = {
          id: t.id,
          kind: t.kind,
          label: t.src.label || t.kind,
          sourceId: t.sourceId,
          name: jobName,
          actors: t.actors,
          source: { file: t.file, cols, rows, frameW: fw, frameH: fh },
          scale: cfg.scale,
          keyFrame: keyId,
          background: P.pickBackground(palette),
          profile,
          stage: "key_pending",
          frames,
          history: [{ at: (/* @__PURE__ */ new Date()).toISOString(), event: "start", archetype: profile.archetype }],
          createdAt: (/* @__PURE__ */ new Date()).toISOString()
        };
        saveJob(root, cfg, job);
        buildReview(root, cfg, job);
        jobs.push({
          ...summary(root, cfg, job, `\u5DF2\u9884\u68C0\u8BC6\u522B\u4E3A\u3010${profile.label}\u3011\u5E76\u5EFA\u4EFB\u52A1\uFF1A\u5207\u5E27\u3001MMPX 2 \u500D\u5E95\u7A3F\u3001\u9501\u5B9A\u8272\u677F`),
          profile: {
            archetype: profile.archetype,
            label: profile.label,
            subject: profile.subject,
            materials: profile.materials,
            lockConfig: profile.lockConfig,
            postProcess: profile.postProcess
          }
        });
      }
      return { jobs };
    }
    var BG_NAMES = { "ff00ff": "magenta", "00ff00": "pure green", "00ffff": "cyan", "ffff00": "yellow", "0000ff": "pure blue" };
    function bgName(rgb) {
      return BG_NAMES[hex(rgb).slice(1)] || hex(rgb);
    }
    function refScale(w, h, target = 1536) {
      return Math.max(2, Math.floor(target / Math.max(w, h)));
    }
    function ensureJobProfile(root, cfg, job, subjectOverride) {
      if (job.profile && !subjectOverride) return job.profile;
      const origGrid = job.frames.map((f) => ({
        row: f.row,
        col: f.col,
        id: f.id,
        img: I.readImage(framePath(root, cfg, job, "orig", f.id))
      }));
      const profile = classifyAsset({
        id: job.id,
        name: job.name,
        kind: job.kind,
        sourceFile: job.source.file,
        cols: job.source.cols,
        rows: job.source.rows,
        frameW: job.source.frameW,
        frameH: job.source.frameH,
        image: origGrid.length === 1 ? origGrid[0].img : null,
        frames: origGrid,
        subjectOverride: subjectOverride || job.profile && job.profile.subject || ""
      });
      job.profile = profile;
      return profile;
    }
    function prepareAi(root, opts = {}) {
      const cfg = loadConfig(root);
      const job = loadJob(root, cfg, opts.job);
      const dir = jobDir(root, cfg, job.id);
      const profile = ensureJobProfile(root, cfg, job, opts.subject || "");
      const scope = opts.scope || (job.stage === "key_pending" || job.stage === "key_review" ? "key" : "sheet");
      const bg = job.background;
      const isEnemy = job.kind !== "walk";
      const subject = profile.subject || (isEnemy ? "monster" : "character");
      const directives = formatPromptDirectives(profile);
      const style = cfg.style ? `
Project art direction: ${cfg.style}` : "";
      const note = opts.note ? `
Extra direction from the reviewer: ${opts.note}` : "";
      const rules = [
        `identical pose, silhouette, proportions${profile.features?.isChibi ? " (round chibi head-to-body ratio, NO sharp V-chin)" : ""}, hairstyle/shape, outfit pieces and their colors`,
        "keep the single outer dark outline exactly where it is (no double outlines)",
        `keep the flat ${bgName(bg)} background (${hex(bg)}) everywhere outside the subject`,
        "no new accessories or weapons, no text, no frame, no ground shadow, no glow, no gradients, no blur, no soft anti-aliased edges, no painterly brushwork"
      ];
      const improve = (profile.promptDirectives?.enhance || []).join("; ") || "cleaner shading with 2-3 tone ramps of the existing colors, crisp highlights, clearer face and eyes, cloth folds, material shine \u2014 it must stay clearly recognizable as the same " + subject;
      const base = (fid) => I.readImage(framePath(root, cfg, job, "base", fid));
      const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
      let refs = [], prompt, layout;
      if (scope === "key") {
        const fid = job.keyFrame;
        const pad = { x: Math.round(fw * 0.25), y: Math.round(fh * 0.15) };
        const canvas = I.fill(I.create(fw + pad.x * 2, fh + pad.y * 2), [...bg, 255]);
        I.blit(canvas, base(fid), pad.x, pad.y, true);
        const k = refScale(canvas.w, canvas.h);
        const file = path2.join(dir, "ref", "key.png");
        I.writePng(file, I.scaleNearest(canvas, k));
        refs.push(rel(root, file));
        layout = { scope, frames: [{ id: fid, x: pad.x / canvas.w, y: pad.y / canvas.h, w: fw / canvas.w, h: fh / canvas.h }], cell: "whole" };
        prompt = [
          `Pixel art sprite redraw. The image shows ONE game sprite on a flat ${bgName(bg)} background, drawn as big square pixels: a ${fw}x${fh} pixel grid where every pixel is a ${k}x${k} block.`,
          directives,
          `Redraw this exact sprite as a higher-quality HD-2D style pixel art sprite on the SAME ${fw}x${fh} pixel grid (same block size, same position in the image).`,
          `Keep: ${rules.join("; ")}.`,
          `Improve: ${improve}.`,
          "Output must be crisp pixel art made of uniform square blocks."
        ].filter(Boolean).join("\n") + style + note;
      } else {
        const keyHd = framePath(root, cfg, job, "hd", job.keyFrame);
        if (!fs2.existsSync(keyHd)) throw new PipelineError("KEY_NOT_READY", '\u5B9A\u7A3F\u5E27\u8FD8\u6CA1\u6709\u9AD8\u6E05\u7A3F\uFF0C\u5148\u505A scope:"key" \u5E76\u5728\u770B\u677F\u4E0A\u786E\u8BA4\u3002');
        const cols = job.source.cols, rows = job.source.rows;
        const pad = { x: Math.round(fw * 0.5), y: Math.round(fh * 0.25) };
        const cw = fw + pad.x * 2, ch = fh + pad.y * 2;
        const canvas = I.fill(I.create(cw * cols, ch * rows), [...bg, 255]);
        const frames = [];
        const wanted = opts.frames && opts.frames.length ? new Set(opts.frames) : null;
        for (const f of job.frames) {
          const x = f.col * cw + pad.x, y = f.row * ch + pad.y;
          I.blit(canvas, base(f.id), x, y, true);
          if (!wanted || wanted.has(f.id)) frames.push({ id: f.id, x: f.col * cw / canvas.w, y: f.row * ch / canvas.h, w: cw / canvas.w, h: ch / canvas.h });
        }
        const k = refScale(canvas.w, canvas.h);
        const file = path2.join(dir, "ref", "sheet.png");
        I.writePng(file, I.scaleNearest(canvas, k));
        const keyCanvas = I.fill(I.create(fw + 16, fh + 16), [...bg, 255]);
        I.blit(keyCanvas, I.readImage(keyHd), 8, 8, true);
        const kk = refScale(keyCanvas.w, keyCanvas.h, 768);
        const keyFile = path2.join(dir, "ref", "key_hd.png");
        I.writePng(keyFile, I.scaleNearest(keyCanvas, kk));
        refs = [rel(root, file), rel(root, keyFile)];
        layout = { scope, cols, rows, frames, cell: "grid" };
        const rowNames = (cfgSource(cfg, job).rowNames || []).map((n, i) => `row ${i + 1}: ${n}`).join(", ");
        prompt = [
          `Image 1 is a sprite sheet of ONE game sprite: ${cols} columns x ${rows} rows of animation frames${rowNames ? ` (${rowNames})` : ""}, each frame drawn as big square pixels (${fw}x${fh} pixel grid per frame, every pixel a ${k}x${k} block) on a flat ${bgName(bg)} background.`,
          directives,
          `Image 2 is the approved HD redraw of one frame of this subject \u2014 use it as the reference for style, shading and detail.`,
          `Redraw EVERY frame of Image 1 in the style of Image 2. Keep the exact sheet layout: same number of frames, same positions, same order, same per-frame pose differences (walk cycle), each frame on the same pixel grid as in Image 1.`,
          `Keep for every frame: ${rules.join("; ")}.`,
          `Improve: ${improve}.`,
          "All frames must look like the same character drawn by the same artist. Output must be crisp pixel art made of uniform square blocks."
        ].filter(Boolean).join("\n") + style + note;
      }
      job.pendingAi = { scope, layout, refs, prompt, preparedAt: (/* @__PURE__ */ new Date()).toISOString() };
      if (scope === "key") job.stage = "key_pending";
      saveJob(root, cfg, job);
      return {
        job: job.id,
        scope,
        references: refs,
        prompt,
        profile: { archetype: profile.archetype, label: profile.label, subject: profile.subject, materials: profile.materials, lockConfig: profile.lockConfig, postProcess: profile.postProcess },
        model: cfg.ai || null,
        inbox: rel(root, path2.join(dir, "inbox")),
        next: "Import every reference image (paths are relative to the project root) with the media tool, call the image-edit model with all references in this order and this prompt, copy the result into the inbox folder, then call ingest with that relative path and the same job and scope."
      };
    }
    function cfgSource(cfg, job) {
      return cfg.sources.find((s) => s.kind === job.kind) || {};
    }
    function ingest(root, opts = {}) {
      const cfg = loadConfig(root);
      const job = loadJob(root, cfg, opts.job);
      const dir = jobDir(root, cfg, job.id);
      const file = path2.isAbsolute(opts.file) ? opts.file : path2.join(root, opts.file);
      if (!fs2.existsSync(file)) throw new PipelineError("FILE_NOT_FOUND", `\u627E\u4E0D\u5230\u8981\u5BFC\u5165\u7684\u56FE\u7247\uFF1A${opts.file}`);
      const src = I.readImage(file);
      const palette = loadPalette(root, cfg, job);
      const thresholds = cfg.thresholds || {};
      const mode = opts.mode || "ai";
      const results = [];
      const stamp = Date.now();
      const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
      let pieces = [];
      if (mode === "manual") {
        if (src.w === fw && src.h === fh) {
          pieces = [{ id: opts.frame || job.keyFrame, img: src, exact: true }];
        } else if (src.w === fw * job.source.cols && src.h === fh * job.source.rows) {
          pieces = job.frames.map((f) => ({ id: f.id, img: I.crop(src, f.col * fw, f.row * fh, fw, fh), exact: true }));
        } else {
          throw new PipelineError("MANUAL_SIZE", `\u753B\u5E08\u7A3F\u5C3A\u5BF8\u5E94\u4E3A\u5355\u5E27 ${fw}\xD7${fh} \u6216\u6574\u5F20 ${fw * job.source.cols}\xD7${fh * job.source.rows}\uFF0C\u6536\u5230 ${src.w}\xD7${src.h}\u3002`);
        }
      } else {
        const pending = job.pendingAi;
        if (!pending) throw new PipelineError("NO_PENDING_AI", "\u6CA1\u6709\u5F85\u5BFC\u5165\u7684 AI \u4EFB\u52A1\uFF0C\u5148\u8C03\u7528 prepare_ai\u3002");
        const scope = opts.scope || pending.scope;
        if (scope !== pending.scope) throw new PipelineError("SCOPE_MISMATCH", `\u4E0A\u4E00\u6B21\u51C6\u5907\u7684\u662F ${pending.scope}\uFF0C\u5BFC\u5165\u65F6 scope \u8981\u4E00\u81F4\u3002`);
        I.writePng(path2.join(dir, "ai", `raw_${scope}_${stamp}.png`), src);
        for (const fr of pending.layout.frames) {
          const x = Math.round(fr.x * src.w), y = Math.round(fr.y * src.h);
          const w = Math.round(fr.w * src.w), h = Math.round(fr.h * src.h);
          const cell = pending.layout.cell === "whole" ? src : I.crop(src, x, y, w, h);
          pieces.push({ id: fr.id, img: cell, exact: false });
        }
      }
      for (const piece of pieces) {
        const f = job.frames.find((ff) => ff.id === piece.id);
        if (!f) continue;
        if (!piece.exact) I.writePng(framePath(root, cfg, job, "ai", f.id), piece.img);
        results.push(processFrame(root, cfg, job, f, piece.img, palette, { ...opts, exact: piece.exact, mode }));
      }
      const profile = ensureJobProfile(root, cfg, job);
      if (pieces.length > 1 && profile.postProcess?.temporalStabilize) {
        applyJobStabilization(root, cfg, job, palette, profile);
      }
      if (mode !== "manual") delete job.pendingAi;
      const keyDone = job.frames.find((f) => f.id === job.keyFrame);
      if (job.stage === "key_pending" && keyDone && keyDone.qa) job.stage = "key_review";
      else if (job.frames.every((f) => f.qa)) job.stage = "review";
      job.history.push({ at: (/* @__PURE__ */ new Date()).toISOString(), event: "ingest", mode, frames: results.map((r) => r.frame), archetype: profile.archetype, stabilized: pieces.length > 1 && Boolean(profile.postProcess?.temporalStabilize) });
      saveJob(root, cfg, job);
      const review = buildReview(root, cfg, job);
      return { job: job.id, stage: job.stage, archetype: profile.archetype, results, review, summary: summary(root, cfg, job) };
    }
    function cleanupOptions(cfg, opts, profile) {
      const lc = profile && profile.lockConfig || {};
      return {
        lockSilhouette: opts.lockSilhouette ?? lc.lockSilhouette ?? cfg.lockSilhouette ?? true,
        lockOutline: opts.lockOutline ?? lc.lockOutline ?? cfg.lockOutline ?? true,
        regionLock: opts.regionLock ?? lc.regionLock ?? cfg.regionLock ?? true,
        regionRadius: opts.regionRadius ?? lc.regionRadius ?? cfg.regionRadius ?? 1,
        optimalAlign: opts.optimalAlign ?? lc.optimalAlign ?? true,
        sameFamilyLock: opts.sameFamilyLock ?? lc.sameFamilyLock ?? false,
        familyDist: opts.familyDist ?? lc.familyDist ?? 0.24,
        neighborSwapDist: opts.neighborSwapDist ?? lc.neighborSwapDist ?? 0.16
      };
    }
    function applyJobStabilization(root, cfg, job, palette, profile) {
      const cols = job.source.cols, rows = job.source.rows;
      const origGrid = Array.from({ length: rows }, () => Array(cols).fill(null));
      const hdGrid = Array.from({ length: rows }, () => Array(cols).fill(null));
      const frameByRC = /* @__PURE__ */ new Map();
      for (const f of job.frames) {
        const hdFile = framePath(root, cfg, job, "hd", f.id);
        if (!fs2.existsSync(hdFile)) continue;
        origGrid[f.row][f.col] = I.readImage(framePath(root, cfg, job, "orig", f.id));
        hdGrid[f.row][f.col] = I.readImage(hdFile);
        frameByRC.set(`${f.row}:${f.col}`, f);
      }
      stabilizeFramesGrid(origGrid, hdGrid, {
        cols,
        rows,
        scale: job.scale,
        headBobLock: profile.postProcess?.headBobLock !== false,
        lrMirrorLock: profile.postProcess?.lrMirrorLock !== false,
        scoreFn: (r, c) => {
          const f = frameByRC.get(`${r}:${c}`);
          if (!f?.qa?.metrics) return 0;
          return (f.qa.metrics.silhouette || 0) * 1.5 + (f.qa.metrics.colorMatch || 0);
        }
      });
      for (const [k, f] of frameByRC.entries()) {
        const [r, c] = k.split(":").map(Number);
        const hd = hdGrid[r][c];
        const orig = origGrid[r][c];
        const qa = measure(hd, orig, palette, job.scale, cfg.thresholds || {});
        I.writePng(framePath(root, cfg, job, "hd", f.id), hd);
        I.writePng(framePath(root, cfg, job, "shrunk", f.id), qa.shrunk);
        f.status = qa.pass ? "hd" : "qa_failed";
        f.qa = { metrics: qa.metrics, pass: qa.pass, failed: qa.failed };
      }
    }
    function processFrame(root, cfg, job, f, img, palette, opts) {
      const base = I.readImage(framePath(root, cfg, job, "base", f.id));
      const orig = I.readImage(framePath(root, cfg, job, "orig", f.id));
      const profile = ensureJobProfile(root, cfg, job);
      let hd, info = {};
      try {
        if (opts.exact) {
          hd = I.binarizeAlpha(I.clone(img));
          info = { exact: true };
        } else {
          const res = cleanupFrame(img, base, palette, cleanupOptions(cfg, opts, profile));
          hd = res.img;
          info = res.info;
        }
      } catch (e) {
        f.status = "failed";
        f.error = e.message;
        f.attempts = (f.attempts || 0) + 1;
        return { frame: f.id, ok: false, error: e.message };
      }
      const qa = measure(hd, orig, palette, job.scale, cfg.thresholds || {});
      I.writePng(framePath(root, cfg, job, "hd", f.id), hd);
      I.writePng(framePath(root, cfg, job, "shrunk", f.id), qa.shrunk);
      f.status = qa.pass ? "hd" : "qa_failed";
      f.qa = { metrics: qa.metrics, pass: qa.pass, failed: qa.failed };
      f.source = opts.mode || f.source || "ai";
      f.attempts = (f.attempts || 0) + 1;
      f.review = "pending";
      delete f.error;
      return { frame: f.id, ok: true, pass: qa.pass, failed: qa.failed, metrics: qa.metrics, cleanup: info };
    }
    function reprocess(root, opts = {}) {
      const cfg = loadConfig(root);
      const job = loadJob(root, cfg, opts.job);
      const dir = jobDir(root, cfg, job.id);
      const profile = ensureJobProfile(root, cfg, job, opts.subject || "");
      if (opts.rebuildPalette) {
        const origs = job.frames.map((f) => I.readImage(framePath(root, cfg, job, "orig", f.id)));
        const palOpts = { ...cfg.palette || {}, shadeColors: profile.lockConfig.shadeColors || 48 };
        fs2.writeFileSync(path2.join(dir, "palette.json"), JSON.stringify(P.toJson(P.buildLockedPalette(origs, palOpts)), null, 2));
      }
      const palette = loadPalette(root, cfg, job);
      const wanted = opts.frames && opts.frames.length ? new Set(opts.frames) : null;
      const results = [];
      for (const f of job.frames) {
        if (wanted && !wanted.has(f.id)) continue;
        const aiFile = framePath(root, cfg, job, "ai", f.id);
        if (!fs2.existsSync(aiFile) || f.source === "manual") continue;
        results.push(processFrame(root, cfg, job, f, I.readImage(aiFile), palette, { ...opts, mode: "ai" }));
      }
      if (results.length > 1 && profile.postProcess?.temporalStabilize) {
        applyJobStabilization(root, cfg, job, palette, profile);
      }
      job.history.push({ at: (/* @__PURE__ */ new Date()).toISOString(), event: "reprocess", frames: results.map((r) => r.frame), options: cleanupOptions(cfg, opts, profile) });
      saveJob(root, cfg, job);
      const review = buildReview(root, cfg, job);
      return { job: job.id, stage: job.stage, results, review, summary: summary(root, cfg, job) };
    }
    function diffOverlay(shrunk, orig) {
      const { rgbToOklab, dist } = require_color();
      const out = I.create(orig.w, orig.h);
      for (let i = 0; i < orig.data.length; i += 4) {
        const a = shrunk.data[i + 3] > 0, b = orig.data[i + 3] > 0;
        if (!a && !b) continue;
        let rgb;
        if (a !== b) rgb = [235, 64, 52];
        else {
          const d = dist(rgbToOklab(shrunk.data[i], shrunk.data[i + 1], shrunk.data[i + 2]), rgbToOklab(orig.data[i], orig.data[i + 1], orig.data[i + 2]));
          if (d >= 0.12) rgb = [245, 200, 40];
          else {
            const g = Math.round((orig.data[i] + orig.data[i + 1] + orig.data[i + 2]) / 3 * 0.6 + 60);
            rgb = [g, g, g];
          }
        }
        out.data[i] = rgb[0];
        out.data[i + 1] = rgb[1];
        out.data[i + 2] = rgb[2];
        out.data[i + 3] = 255;
      }
      return out;
    }
    function buildReview(root, cfg, job) {
      const dir = jobDir(root, cfg, job.id);
      const outDir = path2.join(dir, "review");
      fs2.mkdirSync(outDir, { recursive: true });
      const H = 384;
      const k1 = Math.max(1, Math.floor(H / job.source.frameH));
      const k2 = Math.max(1, Math.floor(H / (job.source.frameH * job.scale)));
      const frames = [];
      for (const f of job.frames) {
        const entry = { id: f.id, row: f.row, col: f.col, status: f.status, review: f.review || null, qa: f.qa || null, images: {} };
        const put = (name, img, k) => {
          const file = path2.join(outDir, `${f.id}_${name}.png`);
          I.writePng(file, I.scaleNearest(img, k));
          entry.images[name] = rel(root, file);
        };
        const orig = I.readImage(framePath(root, cfg, job, "orig", f.id));
        put("orig", orig, k1);
        put("base", I.readImage(framePath(root, cfg, job, "base", f.id)), k2);
        const hdFile = framePath(root, cfg, job, "hd", f.id);
        if (fs2.existsSync(hdFile)) {
          put("hd", I.readImage(hdFile), k2);
          const shrunk = framePath(root, cfg, job, "shrunk", f.id);
          if (fs2.existsSync(shrunk)) put("diff", diffOverlay(I.readImage(shrunk), orig), k1);
        }
        const aiFile = framePath(root, cfg, job, "ai", f.id);
        if (fs2.existsSync(aiFile)) entry.images.ai = rel(root, aiFile);
        frames.push(entry);
      }
      const sheetOf = (layer, scale) => {
        const fw = job.source.frameW * scale, fh = job.source.frameH * scale;
        const sheet = I.create(fw * job.source.cols, fh * job.source.rows);
        let any = false;
        for (const f of job.frames) {
          const file = framePath(root, cfg, job, layer, f.id);
          if (!fs2.existsSync(file)) continue;
          I.blit(sheet, I.readImage(file), f.col * fw, f.row * fh);
          any = true;
        }
        return any ? sheet : null;
      };
      const sheets = {};
      const so = sheetOf("orig", 1);
      if (so) {
        const f = path2.join(outDir, "sheet_orig.png");
        I.writePng(f, I.scaleNearest(so, 4 * job.scale));
        sheets.orig = rel(root, f);
      }
      const sh = sheetOf("hd", job.scale);
      if (sh) {
        const f = path2.join(outDir, "sheet_hd.png");
        I.writePng(f, I.scaleNearest(sh, 4));
        sheets.hd = rel(root, f);
      }
      const data = {
        job: job.id,
        name: job.name,
        label: job.label,
        stage: job.stage,
        keyFrame: job.keyFrame,
        scale: job.scale,
        source: job.source,
        sheets,
        frames,
        palette: readJson(path2.join(dir, "palette.json")),
        updatedAt: (/* @__PURE__ */ new Date()).toISOString()
      };
      fs2.writeFileSync(path2.join(outDir, "review.json"), JSON.stringify(data, null, 2));
      return { file: rel(root, path2.join(outDir, "review.json")), sheets };
    }
    function decide(root, opts = {}) {
      const cfg = loadConfig(root);
      const job = loadJob(root, cfg, opts.job);
      const ids = opts.frames && opts.frames.length ? opts.frames : job.frames.filter((f) => f.qa).map((f) => f.id);
      const verdict = opts.verdict;
      if (!["approve", "reject"].includes(verdict)) throw new PipelineError("BAD_VERDICT", "verdict \u53EA\u80FD\u662F approve \u6216 reject");
      for (const id of ids) {
        const f = job.frames.find((ff) => ff.id === id);
        if (!f) throw new PipelineError("FRAME_NOT_FOUND", `\u4EFB\u52A1 ${job.id} \u6CA1\u6709\u5E27 ${id}`);
        if (verdict === "approve" && !fs2.existsSync(framePath(root, cfg, job, "hd", id))) throw new PipelineError("NO_HD", `\u5E27 ${id} \u8FD8\u6CA1\u6709\u9AD8\u6E05\u7A3F\uFF0C\u4E0D\u80FD\u901A\u8FC7`);
        f.review = verdict === "approve" ? "approved" : "rejected";
        if (opts.note) f.note = opts.note;
      }
      const key = job.frames.find((f) => f.id === job.keyFrame);
      if (job.stage === "key_review" && key.review === "approved") job.stage = job.frames.length > 1 ? "frames_pending" : "approved";
      if (job.stage === "key_review" && key.review === "rejected") job.stage = "key_pending";
      if (job.frames.every((f) => f.review === "approved")) job.stage = "approved";
      job.history.push({ at: (/* @__PURE__ */ new Date()).toISOString(), event: verdict, frames: ids, note: opts.note || null });
      saveJob(root, cfg, job);
      buildReview(root, cfg, job);
      return summary(root, cfg, job);
    }
    function publish(root, opts = {}) {
      const cfg = loadConfig(root);
      const job = loadJob(root, cfg, opts.job);
      const src = cfgSource(cfg, job);
      if (!src.publish) throw new PipelineError("NO_PUBLISH_RULE", `${CONFIG_FILE} \u91CC ${job.kind} \u6CA1\u6709 publish \u914D\u7F6E`);
      const notApproved = job.frames.filter((f) => f.review !== "approved");
      if (notApproved.length && !opts.force) {
        throw new PipelineError("NOT_APPROVED", `\u8FD8\u6709 ${notApproved.length} \u5E27\u6CA1\u901A\u8FC7\u9A8C\u6536\uFF08${notApproved.map((f) => f.id).join(", ")}\uFF09\uFF0C\u5168\u90E8\u901A\u8FC7\u540E\u518D\u63A5\u5165\uFF1B\u786E\u9700\u63D0\u524D\u63A5\u5165\u4F20 force:true\u3002`);
      }
      const fw = job.source.frameW * job.scale, fh = job.source.frameH * job.scale;
      const sheet = I.create(fw * job.source.cols, fh * job.source.rows);
      for (const f of job.frames) {
        const hdFile = framePath(root, cfg, job, "hd", f.id);
        const layer = fs2.existsSync(hdFile) ? hdFile : framePath(root, cfg, job, "base", f.id);
        I.blit(sheet, I.readImage(layer), f.col * fw, f.row * fh);
      }
      const vars = { slug: job.id, sourceId: job.sourceId, scale: job.scale, kind: job.kind };
      const outRel = fmt(src.publish.file, vars);
      vars.resourcePath = fmt(src.publish.resourcePath || outRel, vars);
      I.writePng(path2.join(root, outRel), sheet);
      const changed = [];
      const field = sourceVarField(src);
      for (const fileRel of cfg.actors && cfg.actors.files || []) {
        const file = path2.join(root, fileRel);
        if (!fs2.existsSync(file)) continue;
        const raw = readJson(file);
        const list = actorList(raw);
        for (const a of list) {
          if (String(a[field]) !== String(job.sourceId) || !sourceMatches(src, a, cfg)) continue;
          for (const [k, v] of Object.entries(src.publish.fields || {})) {
            const val = fmt(String(v), vars);
            a[k] = /^-?\d+(\.\d+)?$/.test(val) ? Number(val) : val;
          }
          if (!changed.some((c) => c.id === a.id)) changed.push({ id: a.id, name: a.name });
        }
        fs2.writeFileSync(file, JSON.stringify(raw, null, 2) + "\n");
      }
      job.stage = "published";
      job.published = { at: (/* @__PURE__ */ new Date()).toISOString(), file: outRel, resourcePath: vars.resourcePath, actors: changed };
      job.history.push({ at: job.published.at, event: "publish", file: outRel });
      saveJob(root, cfg, job);
      return { job: job.id, file: outRel, resourcePath: vars.resourcePath, size: `${sheet.w}x${sheet.h}`, actors: changed, actorFiles: cfg.actors && cfg.actors.files || [] };
    }
    function summary(root, cfg, job, note) {
      const count = (pred) => job.frames.filter(pred).length;
      return {
        job: job.id,
        name: job.name,
        label: job.label,
        stage: job.stage,
        keyFrame: job.keyFrame,
        frames: job.frames.length,
        hd: count((f) => !!f.qa),
        qaPassed: count((f) => f.qa && f.qa.pass),
        approved: count((f) => f.review === "approved"),
        rejected: count((f) => f.review === "rejected"),
        dir: rel(root, jobDir(root, cfg, job.id)),
        note: note || void 0
      };
    }
    function status(root, opts = {}) {
      const cfg = loadConfig(root);
      if (opts.job) {
        const job = loadJob(root, cfg, opts.job);
        return { summary: summary(root, cfg, job), frames: job.frames.map((f) => ({ id: f.id, status: f.status, review: f.review || null, qa: f.qa || null, note: f.note || null })) };
      }
      const dir = path2.join(root, cfg.workDir);
      const jobs = fs2.existsSync(dir) ? fs2.readdirSync(dir).filter((d) => fs2.existsSync(path2.join(dir, d, "job.json"))) : [];
      return { project: cfg.project || null, jobs: jobs.map((id) => summary(root, cfg, loadJob(root, cfg, id))) };
    }
    var board = require_board();
    var helpers = { loadJob, jobDir };
    function allJobIds(root, cfg) {
      const dir = path2.join(root, cfg.workDir);
      return fs2.existsSync(dir) ? fs2.readdirSync(dir).filter((d) => fs2.existsSync(path2.join(dir, d, "job.json"))) : [];
    }
    function boardAssets(root, opts = {}) {
      const cfg = loadConfig(root);
      const ids = opts.jobs && opts.jobs.length ? opts.jobs : allJobIds(root, cfg);
      for (const id of ids) buildReview(root, cfg, loadJob(root, cfg, id));
      return { uploads: board.assets(root, cfg, helpers, ids), next: "Upload every file to the review canvas, then call board_write with { jobId: blobUrl }." };
    }
    function boardWrite(root, opts = {}) {
      const cfg = loadConfig(root);
      if (!opts.artifactRoot) throw new PipelineError("ARTIFACT_ROOT_REQUIRED", "\u7F3A\u5C11\u770B\u677F\u753B\u5E03\u76EE\u5F55 artifactRoot");
      if (!opts.blobs || !Object.keys(opts.blobs).length) throw new PipelineError("BLOBS_REQUIRED", 'blobs \u9700\u8981\u662F { \u4EFB\u52A1\u7F16\u53F7: "/_blob/<id>" }');
      for (const [id, url] of Object.entries(opts.blobs)) {
        if (!/^\/_blob\/[A-Za-z0-9._-]+$/.test(url)) throw new PipelineError("BLOB_URL", `\u4EFB\u52A1 ${id} \u7684\u56FE\u7247\u5730\u5740\u5E94\u4E3A /_blob/<id>\uFF0C\u6536\u5230 ${url}`);
      }
      const artifactRoot = path2.isAbsolute(opts.artifactRoot) ? opts.artifactRoot : path2.join(root, opts.artifactRoot);
      return board.write(root, cfg, helpers, artifactRoot, opts.blobs);
    }
    module2.exports = { CONFIG_FILE, PipelineError, loadConfig, resolve, start, prepareAi, ingest, reprocess, decide, publish, status, buildReview, boardAssets, boardWrite };
  }
});

// src/worker.js
var readline = require("node:readline");
var path = require("node:path");
var fs = require("node:fs");
var pipeline = require_pipeline();
var METHODS = {
  "pipeline/start": (p) => pipeline.start(p.root, p.query, p),
  "pipeline/prepare_ai": (p) => pipeline.prepareAi(p.root, p),
  "pipeline/ingest": (p) => pipeline.ingest(p.root, p),
  "pipeline/reprocess": (p) => pipeline.reprocess(p.root, p),
  "pipeline/decide": (p) => pipeline.decide(p.root, p),
  "pipeline/publish": (p) => pipeline.publish(p.root, p),
  "pipeline/status": (p) => pipeline.status(p.root, p),
  "pipeline/board_assets": (p) => pipeline.boardAssets(p.root, p),
  "pipeline/board_write": (p) => pipeline.boardWrite(p.root, p)
};
function checkRoot(params) {
  if (!params || typeof params.root !== "string" || !params.root) {
    throw new pipeline.PipelineError("ROOT_REQUIRED", "\u7F3A\u5C11\u5DE5\u7A0B\u6839\u76EE\u5F55 root");
  }
  const root = path.resolve(params.root);
  if (!fs.existsSync(root)) throw new pipeline.PipelineError("ROOT_NOT_FOUND", `\u5DE5\u7A0B\u76EE\u5F55\u4E0D\u5B58\u5728\uFF1A${root}`);
  return { ...params, root };
}
function run(method, params) {
  const fn = METHODS[method];
  if (!fn) {
    const err = new Error(`Method not found: ${method}`);
    err.rpc = -32601;
    throw err;
  }
  return fn(checkRoot(params));
}
function reply(message) {
  process.stdout.write(JSON.stringify(message) + "\n");
}
if (process.argv[2] === "cli") {
  try {
    const params = JSON.parse(process.argv[4] || "{}");
    if (!params.root) params.root = process.cwd();
    const out = run(process.argv[3], params);
    process.stdout.write(JSON.stringify(out, null, 2) + "\n");
  } catch (e) {
    process.stderr.write(`[${e.code || "ERROR"}] ${e.message}
`);
    if (!e.code) process.stderr.write(String(e.stack) + "\n");
    process.exit(1);
  }
} else {
  readline.createInterface({ input: process.stdin }).on("line", (line) => {
    let request;
    try {
      request = JSON.parse(line);
    } catch {
      reply({ jsonrpc: "2.0", id: null, error: { code: -32700, message: "Parse error" } });
      return;
    }
    if (request.id === void 0) return;
    try {
      const result = run(request.method, request.params || {});
      reply({ jsonrpc: "2.0", id: request.id, result });
    } catch (e) {
      process.stderr.write(`${request.method} failed: ${e.stack || e.message}
`);
      reply({ jsonrpc: "2.0", id: request.id, error: { code: e.rpc || -32e3, message: e.message, data: { code: e.code || "INTERNAL" } } });
    }
  });
}
