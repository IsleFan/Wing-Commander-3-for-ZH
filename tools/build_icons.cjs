// Optional artwork rebuild: npm install --prefix build/icon-tools @resvg/resvg-js@2.6.2
// node tools/build_icons.cjs  (the normal launcher build uses the checked-in files)
const fs = require('node:fs');
const path = require('node:path');
const {Resvg} = require('../build/icon-tools/node_modules/@resvg/resvg-js');
const src = path.resolve(__dirname, '../src');

function render(size, mac) {
    const name = size === 16 ? 'WC3-ZH-16' : size < 48 ? 'WC3-ZH-small' : 'WC3-ZH';
    let svg = fs.readFileSync(path.join(src, 'launcher', name + '.svg'), 'utf8');
    if (mac && size >= 64) {
        // Leave optical margins around the round badge in the Dock.
        svg = svg.replace('viewBox="0 0 256 256"', 'viewBox="-28 -28 312 312"');
    }
    return new Resvg(svg, {fitTo: {mode: 'width', value: size}}).render();
}

// Windows uses bottom-up BGRA bitmaps for small icons, plus an aligned AND mask.
function bitmap(image) {
    const size = image.width, rgba = image.pixels;
    const stride = Math.ceil(size / 32) * 4;
    const mask = 40 + size * size * 4;
    const data = Buffer.alloc(mask + stride * size);
    data.writeUInt32LE(40);
    data.writeUInt32LE(size, 4);
    data.writeUInt32LE(2 * size, 8);
    data.writeUInt16LE(1, 12);
    data.writeUInt16LE(32, 14);
    data.writeUInt32LE(size * size * 4, 20);
    for (let y = 0; y < size; y++) {
        for (let x = 0; x < size; x++) {
            const i = ((size - y - 1) * size + x) * 4;
            const j = 40 + (y * size + x) * 4;
            data[j] = rgba[i+2];
            data[j+1] = rgba[i+1];
            data[j+2] = rgba[i];
            data[j+3] = rgba[i+3];
            if (!rgba[i+3]) data[mask + y * stride + (x >> 3)] |= 128 >> (x % 8);
        }
    }
    return data;
}

const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
const header = Buffer.alloc(6 + 16 * sizes.length);
header.writeUInt16LE(1, 2);
header.writeUInt16LE(sizes.length, 4);
let offset = header.length;
const icons = sizes.map((size, index) => {
    const image = render(size, false);
    const data = size >= 96 ? image.asPng() : bitmap(image);
    const p = 6 + 16 * index;
    header[p] = header[p+1] = size % 256;
    header.writeUInt16LE(1, p+4);
    header.writeUInt16LE(32, p+6);
    header.writeUInt32LE(data.length, p+8);
    header.writeUInt32LE(offset, p+12);
    offset += data.length;
    return data;
});
fs.writeFileSync(path.join(src, 'launcher/WC3-ZH.ico'), Buffer.concat([header, ...icons]));

function chunk(type, data) {
    const prefix = Buffer.alloc(8);
    prefix.write(type);
    prefix.writeUInt32BE(data.length + 8, 4);
    return Buffer.concat([prefix, data]);
}
const types = {icp4:16, icp5:32, icp6:64, ic07:128, ic08:256, ic09:512,
               ic10:1024, ic11:32, ic12:64, ic13:256, ic14:512};
const entries = Object.entries(types).map(([key,size]) => chunk(key, render(size,true).asPng()));
fs.writeFileSync(path.join(src, 'mac/WC3-ZH.icns'), chunk('icns', Buffer.concat(entries)));
