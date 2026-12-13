// Development tool only. Run with Node.js and @resvg/resvg-js 2.6.2.
const { readFileSync, writeFileSync } = require('node:fs');
const { join } = require('node:path');
const { Resvg } = require('@resvg/resvg-js');

const asset = file => join(__dirname, '..', 'Assets', file);
const normal = readFileSync(asset('MFE.svg'), 'utf8');
const compact = readFileSync(asset('MFE-small.svg'), 'utf8');

function render(size, width = size, height = size) {
    const icon = size <= 32 ? compact : normal;
    const x = (width - size) / 2;
    const y = (height - size) / 2;
    const svg = icon.replace(/width="\d+" height="\d+"/, `width="${size}" height="${size}" x="${x}" y="${y}"`);
    const canvas = `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}">${svg}</svg>`;
    return new Resvg(canvas).render().asPng();
}

// PNG-compressed ICO frames. The ICO directory represents 256 px as zero.
const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
const frames = sizes.map(size => render(size));
const directory = Buffer.alloc(6 + 16 * frames.length);
directory.writeUInt16LE(1, 2);
directory.writeUInt16LE(frames.length, 4);
let offset = directory.length;
frames.forEach((frame, i) => {
    const entry = 6 + i * 16;
    directory[entry] = directory[entry + 1] = sizes[i] % 256;
    directory.writeUInt16LE(1, entry + 4);
    directory.writeUInt16LE(32, entry + 6);
    directory.writeUInt32LE(frame.length, entry + 8);
    directory.writeUInt32LE(offset, entry + 12);
    offset += frame.length;
});
writeFileSync(asset('AppIcon.ico'), Buffer.concat([directory, ...frames]));

for (const [name, ...dimensions] of [
    ['Square44x44Logo.targetsize-24_altform-unplated', 24],
    ['Square44x44Logo.targetsize-48_altform-lightunplated', 48],
    ['Square44x44Logo.scale-200', 88],
    ['Square150x150Logo.scale-200', 240, 300, 300],
    ['Wide310x150Logo.scale-200', 240, 620, 300],
    ['SplashScreen.scale-200', 256, 1240, 600],
    ['StoreLogo', 50],
    ['LockScreenLogo.scale-200', 48]
]) {
    writeFileSync(asset(name + '.png'), render(...dimensions));
}
