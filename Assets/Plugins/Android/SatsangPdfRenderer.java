// In-app PDF reader for SatsangSpark.UI.AndroidPdfPages (Learn tab, Sanatan PDFs): Android's built-in
// android.graphics.pdf.PdfRenderer (API 21+, our min SDK is 26). Plain Android APIs only: no third-party code.
// One instance = one open PDF file (read-only). A page is drawn on white into a bitmap of the asked width and written
// as raw RGBA bytes, rows bottom-up (Unity's texture order), into the given file; the C# side reads it back.
// renderPart draws only a rectangle of a larger page (what is on screen while zoomed): sharp without a huge bitmap.
package org.loyadham.satsangspark.pdf;

import android.graphics.Bitmap;
import android.graphics.Color;
import android.graphics.Matrix;
import android.graphics.pdf.PdfRenderer;
import android.os.ParcelFileDescriptor;

import java.io.BufferedOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.OutputStream;

public final class SatsangPdfRenderer {
    private static final int MAX_HEIGHT = 4096;   // a very tall page is drawn narrower instead (texture limit)

    private ParcelFileDescriptor descriptor;
    private PdfRenderer renderer;
    private int lastWidth;

    public SatsangPdfRenderer() { }

    /** Opens the file: its page count, or -1 when it cannot be opened (damaged, password, missing). */
    public synchronized int open(String path) {
        close();
        try {
            descriptor = ParcelFileDescriptor.open(new File(path), ParcelFileDescriptor.MODE_READ_ONLY);
            renderer = new PdfRenderer(descriptor);
            return renderer.getPageCount();
        } catch (Exception e) {
            close();
            return -1;
        }
    }

    /** The page's width in points, 0 when unknown. */
    public synchronized int pageWidth(int index) { return pageSide(index, true); }

    /** The page's height in points, 0 when unknown. */
    public synchronized int pageHeight(int index) { return pageSide(index, false); }

    private int pageSide(int index, boolean width) {
        if (renderer == null || index < 0 || index >= renderer.getPageCount()) return 0;
        try (PdfRenderer.Page page = renderer.openPage(index)) {
            return width ? page.getWidth() : page.getHeight();
        } catch (Exception e) {
            return 0;
        }
    }

    /** Draws page index at the given width into outPath (RGBA, bottom-up). Returns the height, or -1 on failure. */
    public synchronized int render(int index, int width, String outPath) {
        if (renderer == null || index < 0 || index >= renderer.getPageCount() || width <= 0) return -1;
        PdfRenderer.Page page = null;
        Bitmap bitmap = null;
        try {
            page = renderer.openPage(index);
            int w = width;
            int h = Math.max(1, Math.round(w * (float) page.getHeight() / Math.max(1, page.getWidth())));
            if (h > MAX_HEIGHT) {
                w = Math.max(1, Math.round(w * (float) MAX_HEIGHT / h));
                h = MAX_HEIGHT;
            }
            bitmap = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888);
            bitmap.eraseColor(Color.WHITE);   // PDF pages are transparent where nothing is drawn
            page.render(bitmap, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY);
            page.close();
            page = null;

            write(bitmap, outPath);
            lastWidth = w;   // narrower than asked for a very tall page
            return h;
        } catch (Exception | OutOfMemoryError e) {
            return -1;
        } finally {
            if (page != null) page.close();
            if (bitmap != null) bitmap.recycle();
        }
    }

    /**
     * Draws the rectangle x, y (from the top left), w × h of page index as if the whole page were fullWidth × fullHeight
     * pixels, into outPath (RGBA, bottom-up). Returns h, or -1 on failure.
     */
    public synchronized int renderPart(int index, int fullWidth, int fullHeight, int x, int y, int w, int h, String outPath) {
        if (renderer == null || index < 0 || index >= renderer.getPageCount()) return -1;
        if (fullWidth <= 0 || fullHeight <= 0 || w <= 0 || h <= 0 || w > MAX_HEIGHT || h > MAX_HEIGHT) return -1;
        PdfRenderer.Page page = null;
        Bitmap bitmap = null;
        try {
            page = renderer.openPage(index);
            Matrix matrix = new Matrix();   // page points -> bitmap pixels
            matrix.setScale(fullWidth / (float) Math.max(1, page.getWidth()), fullHeight / (float) Math.max(1, page.getHeight()));
            matrix.postTranslate(-x, -y);
            bitmap = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888);
            bitmap.eraseColor(Color.WHITE);
            page.render(bitmap, null, matrix, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY);
            page.close();
            page = null;
            write(bitmap, outPath);
            lastWidth = w;
            return h;
        } catch (Exception | OutOfMemoryError e) {
            return -1;
        } finally {
            if (page != null) page.close();
            if (bitmap != null) bitmap.recycle();
        }
    }

    private static void write(Bitmap bitmap, String outPath) throws IOException {
        int w = bitmap.getWidth();
        int[] row = new int[w];
        byte[] out = new byte[w * 4];
        try (OutputStream stream = new BufferedOutputStream(new FileOutputStream(outPath), 1 << 16)) {
            for (int y = bitmap.getHeight() - 1; y >= 0; y--) {   // bottom row first
                bitmap.getPixels(row, 0, w, 0, y, w, 1);
                for (int x = 0, i = 0; x < w; x++) {
                    int c = row[x];
                    out[i++] = (byte) (c >> 16);   // R
                    out[i++] = (byte) (c >> 8);    // G
                    out[i++] = (byte) c;           // B
                    out[i++] = (byte) (c >>> 24);  // A
                }
                stream.write(out);
            }
        }
    }

    /** The width of the last page drawn (smaller than asked only for a very tall page). */
    public synchronized int lastWidth() { return lastWidth; }

    /** Closes the PDF (safe to call more than once). */
    public synchronized void close() {
        try { if (renderer != null) renderer.close(); } catch (Exception ignored) { }
        try { if (descriptor != null) descriptor.close(); } catch (Exception ignored) { }
        renderer = null;
        descriptor = null;
    }
}
