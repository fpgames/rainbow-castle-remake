/*
 * Decompiled with CFR 0.152.
 */
public final class ah
extends af {
    public ah(ad ad2) {
        super(ad2);
    }

    public final void a(g g2) {
        byte by;
        g g3;
        g2.E = (byte)(g2.E == 4 ? ac.a(4) : 4);
        g2.y = true;
        g2.D = (byte)(ac.a(4) + 1);
        if (g2.E == 4) {
            g2.D = (byte)(g2.D * 2);
            g3 = g2;
            by = 0;
        } else {
            short s2;
            int n2;
            byte by2;
            g2.a(g2.E);
            if (g2.E == 1 || g2.E == 3) {
                int n3 = g2.E == 1 ? 1 : -1;
                by2 = g2.m;
                n2 = g2.u + n3 * g2.D;
                s2 = g2.q;
            } else {
                int n4 = g2.E == 0 ? -1 : 1;
                by2 = g2.m;
                n2 = g2.v + n4 * g2.D;
                s2 = g2.r;
            }
            int n5 = by2 - Math.abs(n2 - s2);
            if (n5 < 0) {
                g2.D = (byte)(g2.D + n5);
            }
            g3 = g2;
            by = 1;
        }
        g3.b(by);
    }
}

