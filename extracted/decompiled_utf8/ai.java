/*
 * Decompiled with CFR 0.152.
 */
public final class ai
extends af {
    public ai(ad ad2) {
        super(ad2);
    }

    public final boolean b(g g2) {
        g2.p = false;
        g2.I = true;
        this.a.b();
        g2.z = false;
        g2.A = (byte)-1;
        return super.b(g2);
    }

    public final void a(g g2) {
        byte by;
        block10: {
            block8: {
                block13: {
                    byte by2;
                    block12: {
                        block11: {
                            block9: {
                                block7: {
                                    if (g2.p) {
                                        g2.D = 1;
                                        g2.E = (byte)((g2.E + 2) % 4);
                                        g2.a(g2.E);
                                        g2.b((byte)1);
                                        g2.p = false;
                                        return;
                                    }
                                    by2 = n.a();
                                    by = g2.E;
                                    g2.D = 1;
                                    if (by2 != 5 || g2.h != 0) break block7;
                                    this.a.b(1, 0);
                                    break block8;
                                }
                                if (by2 != 0) break block9;
                                g2.E = 0;
                                break block10;
                            }
                            if (by2 != 1) break block11;
                            g2.E = 1;
                            break block10;
                        }
                        if (by2 != 2) break block12;
                        g2.E = (byte)2;
                        break block10;
                    }
                    if (by2 != 3) break block13;
                    g2.E = (byte)3;
                    break block10;
                }
                if (g2.z) break block10;
            }
            g2.D = 0;
        }
        if (g2.z && g2.E == (by + 2) % 4) {
            g2.z = false;
            g2.E = by;
            g2.D = 0;
            n.b();
        }
        if (g2.A >= 0) {
            g2.E = g2.A;
            g2.D = 1;
            g2.A = (byte)-1;
        }
        if (g2.D == 0) {
            g2.b((byte)0);
            return;
        }
        g2.b((byte)1);
        g2.a(g2.E);
        g2.I = false;
    }

    public final boolean a(g g2, int n2) {
        byte by = -1;
        if (n2 < 0) {
            byte by2 = this.f(g2);
            by = by2;
            if (by2 >= 0) {
                g2.A = g2.E;
                g2.E = by;
                g2.y = false;
                g2.a(by);
                return true;
            }
        }
        if (n2 >= 0 || by < 0) {
            g2.z = false;
            g2.I = true;
            g2.b((byte)0);
        }
        if (n2 >= 0) {
            this.a.c(n2, (g2.E + 2) % 4);
        }
        return false;
    }

    public final void d(g g2) {
        if (!g2.I) {
            g2.I = true;
            if (this.a.d(g2.u, g2.v)) {
                g2.z = false;
                g2.A = (byte)-1;
                n.b();
                return;
            }
            this.a.d();
        }
    }

    private byte f(g g2) {
        short s2 = g2.u;
        short s3 = g2.v;
        int n2 = -1;
        int n3 = -1;
        switch (g2.E) {
            case 0: {
                if (ai.b(g2, s2 - 1, s3) && ai.b(g2, s2 - 1, s3 - 1)) {
                    n2 = 3;
                }
                if (!ai.b(g2, s2 + 1, s3) || !ai.b(g2, s2 + 1, s3 - 1)) break;
                int n4 = 1;
                break;
            }
            case 1: {
                if (ai.b(g2, s2, s3 - 1) && ai.b(g2, s2 + 1, s3 - 1)) {
                    n2 = 0;
                }
                if (!ai.b(g2, s2, s3 + 1) || !ai.b(g2, s2 + 1, s3 + 1)) break;
                int n4 = 2;
                break;
            }
            case 2: {
                if (ai.b(g2, s2 + 1, s3) && ai.b(g2, s2 + 1, s3 + 1)) {
                    n2 = 1;
                }
                if (!ai.b(g2, s2 - 1, s3) || !ai.b(g2, s2 - 1, s3 + 1)) break;
                int n4 = 3;
                break;
            }
            case 3: {
                if (ai.b(g2, s2, s3 + 1) && ai.b(g2, s2 - 1, s3 + 1)) {
                    n2 = 2;
                }
                if (!ai.b(g2, s2, s3 - 1) || !ai.b(g2, s2 - 1, s3 - 1)) break;
                int n4 = n3 = 0;
            }
        }
        if (n2 >= 0 && n3 >= 0) {
            return -1;
        }
        return (byte)Math.max(n2, n3);
    }

    private static boolean b(g g2, int n2, int n3) {
        try {
            int n4 = n3 * g2.d + n2;
            if ((n4 >= 0 || n4 < g2.f.length) && g2.f[n4] < 7) {
                return true;
            }
        }
        catch (Exception exception) {}
        return false;
    }
}

