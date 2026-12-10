import AppKit
let base = CommandLine.arguments[1]
let names = ["01-front-left", "02-front-right", "03-rear-left", "04-rear-right", "05-left", "06-right", "07-front", "08-rear", "09-top"]
let labels = ["01 · Спереди слева", "02 · Спереди справа", "03 · Сзади слева", "04 · Сзади справа", "05 · Левый бок", "06 · Правый бок", "07 · Спереди", "08 · Сзади", "09 · Сверху"]
let width = 1920, height = 1404
let bitmap = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: width, pixelsHigh: height, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
let context = NSGraphicsContext(bitmapImageRep: bitmap)!
NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = context
NSColor(calibratedWhite: 0.13, alpha: 1).setFill(); NSRect(x:0,y:0,width:width,height:height).fill()
for i in 0..<names.count {
    let x = (i % 3) * 640, y = height - (i / 3 + 1) * 468
    let picture = NSImage(contentsOfFile: base + "/" + names[i] + ".png")!
    picture.draw(in: NSRect(x:x,y:y+40,width:640,height:427))
    let attrs: [NSAttributedString.Key: Any] = [.font:NSFont.systemFont(ofSize:21,weight:.medium),.foregroundColor:NSColor.white]
    (labels[i] as NSString).draw(at: NSPoint(x:x+18,y:y+10),withAttributes:attrs)
}
NSGraphicsContext.restoreGraphicsState()
try bitmap.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:base + "/all-views.png"))
