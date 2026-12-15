import java.awt.image.BufferedImage;
import java.io.File;
import javax.imageio.ImageIO;

// ADB can capture an older WebView frame even after two requestAnimationFrame
// callbacks, while the system bars have already changed to the new palette.
public final class AndroidFrame {
    private static int lightness(int pixel) {
        return (3 * ((pixel >>> 16) & 255) + 6 * ((pixel >>> 8) & 255) + (pixel & 255)) / 10;
    }

    private static boolean matches(BufferedImage image, boolean dark) {
        if (image == null || image.getWidth() < 320 || image.getHeight() < image.getWidth()) return false;
        int w = image.getWidth(), h = image.getHeight();
        int expected = dark ? 0x000000 : 0xe6f3ff;
        for (int y : new int[]{h / 100, h - h / 100}) {
            if ((image.getRGB(w / 3, y) & 0xffffff) != expected) return false;
        }
        // Check the header, calendar and two areas of schoolwork independently.
        // A single-colour loading screen must not pass even if the palette matches.
        int contrast = 0;
        for (int section = 0; section < 4; section++) {
            int foreground = 0, samples = 0;
            for (int y = h * (8 + 20 * section) / 100; y < h * (28 + 20 * section) / 100; y += 5) {
                for (int x = w / 20; x < w * 19 / 20; x += 5) {
                    int value = lightness(image.getRGB(x, y));
                    if (dark ? value < 85 : value > 158) foreground++;
                    if (dark ? value > 164 : value < 95) contrast++;
                    samples++;
                }
            }
            if (foreground * 100 < samples * 72) return false;
        }
        return contrast > w * h / 10000;
    }

    public static void main(String[] args) throws Exception {
        if (args.length != 2 || !args[1].matches("[12]")) throw new IllegalArgumentException("Expected screenshot and round");
        if (!matches(ImageIO.read(new File(args[0])), args[1].equals("1"))) System.exit(1);
        System.out.println("Verified rendered Android frame, round " + args[1]);
    }
}
