// In-app PDF reader for SatsangSpark.UI.IosPdfPages (Learn tab): Apple's PDFKit (iOS 11+, our minimum is 15), no
// third-party code. The iPhone / iPad counterpart of Plugins/Android/SatsangPdfRenderer.java.
// One handle = one open PDF file (a retained PDFDocument), closed with _SatsangSpark_PdfClose. The page is drawn on
// white straight into the caller's memory: RGBA, 4 bytes per pixel, rows bottom-up (Unity's texture order).
// Files only (never a URL from the internet), nothing is written and nothing is reported anywhere. Main thread only.
// UNTESTED: needs a Mac with Xcode and an iPhone / iPad. PDFKit.framework is added by Editor/IosPdfKit.cs.
#import <Foundation/Foundation.h>
#import <CoreGraphics/CoreGraphics.h>
#import <PDFKit/PDFKit.h>
#include <stdint.h>

// Unity's Xcode project compiles with ARC; the handle is also right without it.
#if __has_feature(objc_arc)
#define SATSANGSPARK_RELEASE(object)
#else
#define SATSANGSPARK_RELEASE(object) [(object) release]
#endif

static PDFPage* SatsangSpark_PdfPage(void* handle, int index)
{
    if (handle == NULL || index < 0) return nil;
    PDFDocument* document = (__bridge PDFDocument*)handle;
    return (NSUInteger)index < document.pageCount ? [document pageAtIndex:(NSUInteger)index] : nil;
}

// The visible page (its crop box) as it is read: a page turned by 90 or 270 degrees has its sides swapped.
static CGSize SatsangSpark_PdfSize(PDFPage* page)
{
    CGSize size = [page boundsForBox:kPDFDisplayBoxCropBox].size;
    return page.rotation % 180 != 0 ? CGSizeMake(size.height, size.width) : size;
}

// Opens the file: a handle, or NULL when it cannot be opened (missing, damaged, password, no pages).
extern "C" void* _SatsangSpark_PdfOpen(const char* path)
{
    if (path == NULL) return NULL;
    @autoreleasepool
    {
        NSURL* file = [NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
        PDFDocument* document = [[PDFDocument alloc] initWithURL:file];
        if (document == nil) return NULL;
        void* handle = NULL;
        if (!document.isLocked && document.pageCount > 0)
            handle = (void*)CFRetain((__bridge CFTypeRef)document);   // released in _SatsangSpark_PdfClose
        SATSANGSPARK_RELEASE(document);
        return handle;
    }
}

extern "C" int _SatsangSpark_PdfPageCount(void* handle)
{
    return handle == NULL ? 0 : (int)((__bridge PDFDocument*)handle).pageCount;
}

// The page's size in points; false when unknown.
extern "C" bool _SatsangSpark_PdfPageSize(void* handle, int index, float* width, float* height)
{
    if (width == NULL || height == NULL) return false;
    @autoreleasepool
    {
        PDFPage* page = SatsangSpark_PdfPage(handle, index);
        if (page == nil) return false;
        CGSize size = SatsangSpark_PdfSize(page);
        *width = (float)size.width;
        *height = (float)size.height;
        return size.width > 0 && size.height > 0;
    }
}

// Draws the rectangle x, y (from the top left), w x h of the page as if the whole page were fullWidth x fullHeight pixels
// into pixels (length bytes, exactly w * h * 4). The whole page: x = y = 0, w = fullWidth, h = fullHeight.
extern "C" bool _SatsangSpark_PdfRender(void* handle, int index, int fullWidth, int fullHeight, int x, int y, int w, int h,
    uint8_t* pixels, int length)
{
    if (pixels == NULL || fullWidth <= 0 || fullHeight <= 0 || w <= 0 || h <= 0) return false;
    if ((int64_t)w * h * 4 != (int64_t)length) return false;
    @autoreleasepool
    {
        PDFPage* page = SatsangSpark_PdfPage(handle, index);
        if (page == nil) return false;
        CGSize size = SatsangSpark_PdfSize(page);
        if (size.width <= 0 || size.height <= 0) return false;

        CGColorSpaceRef colors = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
        if (colors == NULL) return false;
        CGContextRef context = CGBitmapContextCreate(pixels, (size_t)w, (size_t)h, 8, (size_t)w * 4, colors,
            (uint32_t)kCGImageAlphaPremultipliedLast | (uint32_t)kCGBitmapByteOrder32Big);   // R, G, B, A in memory
        CGColorSpaceRelease(colors);
        if (context == NULL) return false;

        CGContextSetRGBFillColor(context, 1, 1, 1, 1);   // PDF pages are transparent where nothing is drawn
        CGContextFillRect(context, CGRectMake(0, 0, w, h));
        CGContextSetInterpolationQuality(context, kCGInterpolationHigh);
        // The first row in memory is the top of a bitmap context; Unity wants the bottom row first: draw it upside down.
        CGContextTranslateCTM(context, 0, h);
        CGContextScaleCTM(context, 1, -1);
        // PDF points start at the bottom left: the wanted part moves to the origin, then points become pixels.
        CGContextTranslateCTM(context, -(CGFloat)x, -(CGFloat)(fullHeight - y - h));
        CGContextScaleCTM(context, fullWidth / size.width, fullHeight / size.height);
        [page drawWithBox:kPDFDisplayBoxCropBox toContext:context];   // honours the page's rotation and box
        CGContextFlush(context);
        CGContextRelease(context);
        return true;
    }
}

extern "C" void _SatsangSpark_PdfClose(void* handle)
{
    if (handle != NULL) CFRelease((CFTypeRef)handle);
}
