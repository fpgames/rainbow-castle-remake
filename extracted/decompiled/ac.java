/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 *  javax.microedition.lcdui.Image
 */
import java.io.DataInputStream;
import java.util.Random;
import java.util.Vector;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;

public final class ac {
    public static Image[] a = new Image[]{Image.createImage((int)176, (int)220), Image.createImage((int)176, (int)220)};
    public static Graphics[] b = new Graphics[]{a[0].getGraphics(), a[1].getGraphics()};
    private static Random f = new Random(System.currentTimeMillis());
    public static byte[] c = new byte[12288];
    public static DataInputStream d;
    public static int e;
    private static f g;
    private static f h;
    private static final char[] i;
    private static byte[] j;

    static {
        g = new f(99);
        h = new f(99);
        i = new char[]{'0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '+', '-'};
        j = new byte[9];
    }

    public static int a(int n2) {
        return Math.abs(f.nextInt()) % n2;
    }

    private static int a(String string, char c2, int n2, int n3, f f2) {
        boolean bl = true;
        f2.c();
        f2.a(n2 - 1);
        int n4 = n2;
        while (n4 < n3) {
            char c3 = string.charAt(n4);
            if (c2 == ' ' && c3 == '\"' && string.charAt(n4 - 1) != '\\') {
                boolean bl2 = bl = !bl;
            }
            if (bl && c3 == c2) {
                f2.a(n4);
            }
            ++n4;
        }
        f2.a(n3);
        return f2.a - 1;
    }

    public static Object[] a(String string, char c2, char c3) {
        Object[] objectArray = new Object[ac.a(string, c2, 0, string.length(), g) - 1];
        int n2 = 0;
        while (n2 < objectArray.length) {
            String[] stringArray = new String[ac.a(string, c3, g.b(n2) + 1, g.b(n2 + 1), h)];
            int n3 = 0;
            while (n3 < stringArray.length) {
                int n4;
                int n5 = h.b(n3) + 1;
                if (string.charAt(n5) == '\"') {
                    ++n5;
                }
                if (string.charAt((n4 = h.b(n3 + 1)) - 1) == '\"') {
                    --n4;
                }
                stringArray[n3] = string.substring(n5, n4);
                ++n3;
            }
            objectArray[n2] = stringArray;
            ++n2;
        }
        return objectArray;
    }

    public static String a(DataInputStream dataInputStream) {
        try {
            int n2 = dataInputStream.readUnsignedByte();
            if (n2 > 0) {
                if (n2 == 255) {
                    n2 = dataInputStream.readUnsignedShort();
                    n2 = n2 >> 8 | (n2 & 0xFF) << 8;
                }
                dataInputStream.readFully(c, 0, n2);
                return new String(c, 0, n2, "UTF-8");
            }
            return null;
        }
        catch (Exception exception) {
            return null;
        }
    }

    public static Object[] b(DataInputStream dataInputStream) {
        String string = ac.a(dataInputStream);
        if (string != null && string.length() > 0) {
            return ac.a(string, ';', ' ');
        }
        return null;
    }

    public static m c(DataInputStream dataInputStream) {
        String string = ac.a(dataInputStream);
        if (string != null && string.length() > 0) {
            Object[] objectArray = ac.a(string, ';', ' ');
            return new m(objectArray);
        }
        return null;
    }

    public static short[] d(DataInputStream dataInputStream) {
        Object[] objectArray = ac.b(dataInputStream);
        if (objectArray != null) {
            String[] stringArray = (String[])objectArray[0];
            short[] sArray = new short[stringArray.length];
            int n2 = 0;
            while (n2 < stringArray.length) {
                sArray[n2] = (short)Integer.parseInt(stringArray[n2]);
                ++n2;
            }
            return sArray;
        }
        return null;
    }

    public static void a(String string, int n2) {
        DataInputStream dataInputStream;
        if (n2 == -1) {
            dataInputStream = new DataInputStream(string.getClass().getResourceAsStream(string));
        } else {
            string = ac.b(string, n2);
            dataInputStream = new DataInputStream(string.getClass().getResourceAsStream(string));
        }
        d = dataInputStream;
        e = -1;
    }

    private static String b(String string, int n2) {
        StringBuffer stringBuffer = new StringBuffer(79);
        stringBuffer.append(string.substring(0, string.indexOf("."))).append('/').append(n2);
        if (string.indexOf("mapdata") > -1) {
            stringBuffer.append(".map");
        } else if (string.indexOf("scene") > -1) {
            stringBuffer.append(".sce");
        } else {
            stringBuffer.append(".png");
        }
        return stringBuffer.toString();
    }

    public static int a(String string, int n2, int n3) {
        int n4 = 1;
        if (string.charAt(n2) == '-') {
            n4 = -1;
            ++n2;
        }
        int n5 = 0;
        int n6 = 1;
        while (n3-- > n2) {
            int n7;
            n5 += (string.charAt(n3) - 48) * n7;
            n6 = n7 = n7 * 10;
        }
        return n5 * n4;
    }

    public static int a(char c2) {
        if (c2 > '\u0100') {
            return 16;
        }
        return 8;
    }

    public static int a(String string) {
        if (string == null) {
            return 0;
        }
        int n2 = 0;
        int n3 = 0;
        while (n3 < string.length()) {
            if (string.charAt(n3) == '\\') {
                ++n3;
            } else {
                n2 += ac.a(string.charAt(n3));
            }
            ++n3;
        }
        return n2;
    }

    /*
     * Unable to fully structure code
     */
    public static void a(Graphics var0, int var1_1, int var2_2, int var3_3, int var4_4, boolean var5_5) {
        block9: {
            block8: {
                block7: {
                    block6: {
                        var6_6 = var3_3 > 0;
                        var3_3 = Math.abs(var3_3);
                        var7_7 = 0;
                        if (var3_3 != 0) ** GOTO lbl10
                        ++var7_7;
                        ac.j[0] = 0;
                        break block6;
lbl-1000:
                        // 1 sources

                        {
                            ac.j[var7_7++] = (byte)(var3_3 % 10);
                            var3_3 /= 10;
lbl10:
                            // 2 sources

                            ** while (var3_3 > 0)
                        }
                    }
                    if (var5_5) {
                        ac.j[var7_7++] = (byte)(var6_6 != false ? 10 : 11);
                    }
                    var8_8 = var1_1;
                    if (var4_4 != 1) break block7;
                    v0 = var1_1;
                    v1 = 8 * var7_7 / 2;
                    break block8;
                }
                if (var4_4 != 2) break block9;
                v0 = var1_1;
                v1 = 8 * var7_7;
            }
            var8_8 = v0 - v1;
        }
        var9_9 = var7_7 - 1;
        while (var9_9 >= 0) {
            var0.drawChar(ac.i[ac.j[var9_9]], var8_8, var2_2, 0);
            var8_8 += 8;
            --var9_9;
        }
    }

    /*
     * Unable to fully structure code
     */
    public static void a(Graphics var0, String var1_1, int var2_2, int var3_3, int var4_4, boolean var5_5, int var6_6) {
        block5: {
            var7_7 = 0;
            var8_8 = var4_4 > 0;
            if ((var4_4 = Math.abs(var4_4)) != 0) ** GOTO lbl9
            ++var7_7;
            ac.j[0] = 0;
            break block5;
lbl-1000:
            // 1 sources

            {
                ac.j[var7_7++] = (byte)(var4_4 % 10);
                var4_4 /= 10;
lbl9:
                // 2 sources

                ** while (var4_4 > 0)
            }
        }
        var9_9 = a.a(var1_1);
        var10_10 = var9_9.a();
        if (var5_5) {
            ac.j[var7_7++] = (byte)(var8_8 != false ? 10 : 11);
        }
        if (var6_6 == 1) {
            var2_2 -= var9_9.a() * var7_7 / 2;
        }
        if (var6_6 == 2) {
            var2_2 -= var9_9.a() * var7_7;
        }
        var11_11 = var7_7 - 1;
        while (var11_11 >= 0) {
            var9_9.a(var0, ac.j[var11_11], var2_2, var3_3);
            var2_2 += var10_10;
            --var11_11;
        }
    }

    public static int a(Graphics graphics, String string, int n2, int n3, int n4) {
        int n5 = 1;
        int n6 = n2;
        int n7 = n3;
        graphics.setColor(0xFFFFFF);
        int n8 = 0;
        while (n8 < string.length()) {
            block8: {
                char c2;
                block9: {
                    block7: {
                        c2 = string.charAt(n8);
                        if (c2 != '\\') break block7;
                        if ((c2 = string.charAt(++n8)) == 'c') {
                            graphics.setColor(0xFFFFFF);
                        }
                        if (c2 == 'b') {
                            graphics.setColor(0xFFFF00);
                        }
                        break block8;
                    }
                    if (n6 + ac.a(c2) <= n2 + n4 && c2 != '|') break block9;
                    n6 = n2;
                    n7 += 19;
                    ++n5;
                    if (c2 == '|') break block8;
                }
                graphics.drawChar(c2, n6, n7, 0);
                n6 += ac.a(c2);
            }
            ++n8;
        }
        return n5;
    }

    public static void a(Vector vector, String[] stringArray, String[] stringArray2, int[] nArray) {
        int n2 = 0;
        while (n2 < stringArray.length) {
            z z2 = new z(0, 0, stringArray[n2], stringArray2 == null ? "" : stringArray2[n2], 0, null, null);
            new z(0, 0, stringArray[n2], stringArray2 == null ? "" : stringArray2[n2], 0, null, null).j = (byte)(nArray == null ? -1 : nArray[n2]);
            vector.addElement(z2);
            ++n2;
        }
    }

    public static int b(int n2) {
        if (n2 > 0) {
            return 1;
        }
        if (n2 < 0) {
            return -1;
        }
        return 0;
    }

    public static int b(String string) {
        int n2 = string.indexOf(95, 0);
        if (n2 < 0) {
            return -1;
        }
        return ac.a(string, n2 + 1, string.length());
    }

    public static short c(int n2) {
        int n3 = 10;
        int n4 = 0;
        int n5 = 1;
        while (n5 <= n2) {
            n4 = n3;
            n3 = (n3 + 20) * 13 / 10;
            ++n5;
        }
        return (short)(n3 - n4);
    }

    public static int a(int n2, int n3) {
        if (n2 < 0) {
            return 0;
        }
        if (n2 > n3) {
            return n3;
        }
        return n2;
    }

    public static void a(Graphics graphics, int n2, int n3, int n4, int n5, int n6) {
        int n7 = n6 * 2;
        graphics.setColor(524444);
        graphics.fillRect(n2 - n6, n3 - n6, n4 + n7, n5 + n7);
        graphics.setColor(0xB2B2B2);
        graphics.drawRect(n2 - n6 - 1, n3 - n6 - 1, n4 + n7 + 1, n5 + n7 + 1);
        graphics.setColor(0xFFFFFF);
        ac.a(graphics, n2 - n6 - 2, n3 - n6 - 2, n4 + n7 + 3, n5 + n7 + 3);
    }

    public static void a(Graphics graphics, int n2, int n3, int n4, int n5) {
        int n6 = n2 + n4;
        int n7 = n3 + n5;
        graphics.drawLine(n2 + 1, n3, n6 - 1, n3);
        graphics.drawLine(n2 + 1, n7, n6 - 1, n7);
        graphics.drawLine(n2, n3 + 1, n2, n7 - 1);
        graphics.drawLine(n6, n3 + 1, n6, n7 - 1);
    }
}

