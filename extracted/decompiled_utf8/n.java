/*
 * Decompiled with CFR 0.152.
 */
public final class n {
    private static boolean[] a = new boolean[6];

    public static void a(boolean bl, int n2) {
        int n3;
        int n4 = -1;
        if (n2 == 1 || n2 == 50) {
            n3 = 0;
        } else if (n2 == 5 || n2 == 54) {
            n3 = 1;
        } else if (n2 == 6 || n2 == 53) {
            n3 = 2;
        } else if (n2 == 2 || n2 == 52) {
            n3 = 3;
        } else if (n2 == -6 || n2 == 49 || n2 == -5) {
            n3 = 4;
        } else if (n2 == -7 || n2 == 51) {
            n3 = n4 = 5;
        }
        if (n4 >= 0) {
            n.a[n4] = bl;
        }
    }

    public static boolean a(int n2) {
        return a[n2];
    }

    public static byte a() {
        byte by = 0;
        while (by < a.length) {
            byte by2;
            if (a[by2]) {
                return by2;
            }
            by = by2 = (byte)(by2 + 1);
        }
        return -1;
    }

    public static void b() {
        int n2 = 0;
        while (n2 < 6) {
            n.a[n2] = false;
            ++n2;
        }
    }
}

