// Turns every Markdown file in samples/ into a PDF in samples/pdf/.
// Supports only what the samples use: # and ## headings, paragraphs, and tables.
import { createWriteStream } from 'node:fs'
import { mkdir, readdir, readFile } from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { finished } from 'node:stream/promises'
import PDFDocument from 'pdfkit'

const samples = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../samples')
const margin = 56
const cellPadding = 6

function parseBlocks(markdown) {
    return markdown
        .replaceAll('\r\n', '\n')
        .split(/\n{2,}/)
        .map((block) => block.trim())
        .filter(Boolean)
}

function parseTable(block) {
    return block
        .split('\n')
        .map((line) => line.slice(1, -1).split('|').map((cell) => cell.trim()))
        .filter((cells) => !cells.every((cell) => /^-+$/.test(cell)))
}

function drawTable(doc, rows) {
    const width = doc.page.width - 2 * margin
    const columns = [width * 0.28, width * 0.72]

    rows.forEach((cells, rowIndex) => {
        doc.font(rowIndex === 0 ? 'Helvetica-Bold' : 'Helvetica').fontSize(10.5)
        const height =
            Math.max(...cells.map((cell, i) => doc.heightOfString(cell, { width: columns[i] - 2 * cellPadding }))) +
            2 * cellPadding

        if (doc.y + height > doc.page.height - margin) {
            doc.addPage()
        }

        const top = doc.y
        let left = margin
        cells.forEach((cell, i) => {
            doc.rect(left, top, columns[i], height).lineWidth(0.75).stroke('#555555')
            doc.fillColor('#111111').text(cell, left + cellPadding, top + cellPadding, {
                width: columns[i] - 2 * cellPadding,
            })
            left += columns[i]
        })
        doc.x = margin
        doc.y = top + height
    })
    doc.moveDown(1)
}

function drawHeading(doc, text, size) {
    // Keep a heading together with at least a few lines of what follows it.
    if (doc.y > doc.page.height - margin - 120) {
        doc.addPage()
    }
    doc.font('Helvetica-Bold').fontSize(size).fillColor('#111111').text(text)
    doc.moveDown(0.6)
}

async function convert(source, target) {
    const doc = new PDFDocument({ size: 'LETTER', margin, info: { Title: path.basename(source, '.md') } })
    const output = createWriteStream(target)
    doc.pipe(output)

    for (const block of parseBlocks(await readFile(source, 'utf8'))) {
        if (block.startsWith('## ')) {
            drawHeading(doc, block.slice(3), 14)
        } else if (block.startsWith('# ')) {
            drawHeading(doc, block.slice(2), 19)
        } else if (block.startsWith('|')) {
            drawTable(doc, parseTable(block))
        } else {
            doc.font('Helvetica').fontSize(11).fillColor('#111111').text(block.replaceAll('\n', ' '), { lineGap: 2 })
            doc.moveDown(0.8)
        }
    }

    doc.end()
    await finished(output)
}

for (const folder of ['policies', 'requests']) {
    const targetFolder = path.join(samples, 'pdf', folder)
    await mkdir(targetFolder, { recursive: true })

    for (const file of (await readdir(path.join(samples, folder))).filter((name) => name.endsWith('.md')).sort()) {
        const target = path.join(targetFolder, file.replace(/\.md$/, '.pdf'))
        await convert(path.join(samples, folder, file), target)
        console.log(path.relative(samples, target))
    }
}