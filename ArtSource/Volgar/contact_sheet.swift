import AppKit
let base = CommandLine.arguments[1]
let names = ["Seven-front", "Seven-rear", "Seven-side", "Taiga-front", "Taiga-rear", "Taiga-side"]
let labels = ["Семёрка · спереди", "Семёрка · сзади", "Семёрка · сбоку", "Тайга · спереди", "Тайга · сзади", "Тайга · сбоку"]
let width = 1920, height = 936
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
