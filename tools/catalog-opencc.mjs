// Reproduce only the cn -> tw configuration from the GUI's content-locked converter.
// Prints apply_patch input; does not write files or require npm packages.
import { execFileSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { runInNewContext } from 'node:vm'

const commit = '65952d8da5fa90de72d4d210b9c25e5953bd7ac1'
const root = `repos/TDGOTT-K/NewFitLabGui/contents/src/lib/i18n/vendor/`
const source = execFileSync('gh', ['api', '-H', 'Accept: application/vnd.github.raw+json',
  `${root}opencc.js?ref=${commit}`], { maxBuffer: 4000000 })
const sha = bytes => createHash('sha256').update(bytes).digest('hex')
const checkoutSha = sha(source.toString().replaceAll('\n', '\r\n'))
if (checkoutSha !== '5c36f844df8321630d2ef260743de821ddb3a17b9637d98309b9d4bcfbeaf921') {
  throw new Error('GUI converter content changed')
}
const capture = runInNewContext(source.toString().replace('export{Z as toTraditional};',
  ';({s,c,h,p,N,L,convert:Z})'))
const dictionaries = ['s', 'c', 'h', 'p', 'N', 'L']
const target = process.argv[2]
const vectors = ['裂谷级', '头发发展', '干杯干燥', '里面后台', '鼠标软件', 'Rifter ABC-123',
  '⿰木风', '𰻞级', '“战斗”', '', '⿰⿱木风发', '⿲木木', 'é é Ü ß İstanbul', '发型发现发展',
  '重庆银行里面', '皇后头发', '打印机服务器', '⿱木𰻞级', '𝄞😀后台']
const words = [...new Set(dictionaries.flatMap(key => capture[key].split('|')
  .flatMap(entry => entry.split(' ').slice(0, 2))))].sort()
const corpus = words.map(word => `${word}\t${capture.convert(word)}\n`).join('')
if (target === 'info') {
  console.log(JSON.stringify({ commit, sourceSha256: sha(source), checkoutSha, dictionaries: dictionaries.map(key => {
    const bytes = Buffer.from(capture[key].split('|').join('\n') + '\n')
    return { key, entries: capture[key].split('|').length, bytes: bytes.length, sha256: sha(bytes) }
  }), corpusCount: words.length, corpusSha256: sha(corpus),
  vectors: vectors.map(input => [input, capture.convert(input)]) }, null, 2))
} else if (target === 'fixture') {
  const fixture = { sourceSha256: sha(source), checkoutSha, corpusCount: words.length,
    corpusSha256: sha(corpus), dictionaries: dictionaries.map(key => ({ key,
      sha256: sha(capture[key].split('|').join('\n') + '\n') })),
    vectors: vectors.map(input => [input, capture.convert(input)]) }
  console.log('*** Begin Patch\n*** Add File: tests/fixtures/catalog-alias/conformance.json\n' +
    JSON.stringify(fixture, null, 2).split('\n').map(line => '+' + line).join('\n') + '\n*** End Patch')
} else if (target === 'license' || target === 'notices') {
  const file = target === 'license' ? 'LICENSE.txt' : 'THIRD-PARTY-LICENSES.md'
  const text = execFileSync('gh', ['api', '-H', 'Accept: application/vnd.github.raw+json',
    `${root}${file}?ref=${commit}`]).toString()
  console.log(`*** Begin Patch\n*** Add File: src/NEngine.Host/Fitting/OpenCc/${file}\n` +
    text.trimEnd().split('\n').map(line => '+' + line).join('\n') + '\n*** End Patch')
} else if (dictionaries.includes(target)) {
  const entries = capture[target].split('|')
  const offset = Number(process.argv[3] ?? 0)
  const count = Number(process.argv[4] ?? entries.length)
  const path = `src/NEngine.Host/Fitting/OpenCc/${target}.txt`
  const header = offset === 0 ? `*** Add File: ${path}\n` : `*** Update File: ${path}\n@@\n ${entries[offset - 1]}\n`
  console.log(`*** Begin Patch\n${header}` + entries.slice(offset, offset + count)
    .map(line => '+' + line).join('\n') + '\n*** End Patch')
} else {
  throw new Error('Expected info, license, notices or dictionary key')
}
