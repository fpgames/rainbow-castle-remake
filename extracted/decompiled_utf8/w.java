/*
 * Decompiled with CFR 0.152.
 */
public final class w {
    private static int a = 20480;
    private static byte b = (byte)126;

    public static byte[] a(byte[] byArray) {
        byte[] byArray2 = new byte[byArray.length + 10];
        int n2 = 0;
        int n3 = 0;
        while (n3 < byArray.length) {
            int n4 = n3;
            while (n4 < byArray.length) {
                if (byArray[n4] != byArray[n3] || n4 - n3 > b) {
                    ++n4;
                    break;
                }
                ++n4;
            }
            byte by = (byte)(n4 - n3 - 1);
            if (by > 3) {
                byArray2[n2++] = b;
                byArray2[n2++] = by;
                byArray2[n2++] = byArray[n3];
                n3 += by - 1;
            } else {
                byte by2;
                int n5;
                byte[] byArray3;
                if (byArray[n3] == b) {
                    byArray2[n2++] = b;
                    byArray2[n2++] = 1;
                    byArray3 = byArray2;
                    n5 = n2++;
                    by2 = b;
                } else {
                    byArray3 = byArray2;
                    n5 = n2++;
                    by2 = byArray[n3];
                }
                byArray3[n5] = by2;
            }
            ++n3;
        }
        byte[] byArray4 = new byte[n2];
        System.arraycopy(byArray2, 0, byArray4, 0, n2);
        return byArray4;
    }

    public static byte[] b(byte[] byArray) {
        byte[] byArray2 = new byte[a];
        int n2 = 0;
        int n3 = 0;
        while (n3 < byArray.length) {
            if (byArray[n3] == b) {
                byte by = byArray[n3 + 2];
                int n4 = 0;
                while (n4 < byArray[n3 + 1]) {
                    byArray2[n2++] = by;
                    ++n4;
                }
                n3 += 2;
            } else {
                byArray2[n2++] = byArray[n3];
            }
            ++n3;
        }
        byte[] byArray3 = new byte[n2];
        System.arraycopy(byArray2, 0, byArray3, 0, n2);
        return byArray3;
    }
}

