/*
 * Decompiled with CFR 0.152.
 */
public final class i
extends af {
    public i(ad ad2) {
        super(ad2);
    }

    public final void a(g g2) {
        while (g2.l != null && !g2.n) {
            byte by;
            String[] stringArray = (String[])g2.l.c();
            if (stringArray[0].equals("wait")) {
                int n2 = Integer.parseInt(stringArray[1]);
                g2.E = (byte)4;
                if (g2.o) {
                    g2.b((byte)0);
                }
                g2.D = (byte)n2;
                return;
            }
            if (stringArray[0].equals("xmove") || stringArray[0].equals("xmoveto")) {
                int n3;
                int n4 = Integer.parseInt(stringArray[1]);
                if (stringArray[0].equals("xmoveto")) {
                    n3 = n4 - g2.u;
                }
                g2.E = (byte)(n3 > 0 ? 1 : 3);
                g2.b((byte)1);
                if (g2.o) {
                    g2.a(g2.E);
                }
                g2.D = (byte)Math.abs(n3);
                return;
            }
            if (stringArray[0].equals("ymove") || stringArray[0].equals("ymoveto")) {
                int n5;
                int n6 = Integer.parseInt(stringArray[1]);
                if (stringArray[0].equals("ymoveto")) {
                    n5 = n6 - g2.v;
                }
                g2.E = (byte)(n5 > 0 ? 2 : 0);
                g2.b((byte)1);
                if (g2.o) {
                    g2.a(g2.E);
                }
                g2.D = (byte)Math.abs(n5);
                return;
            }
            if (stringArray[0].equals("trigger")) {
                this.a.a(a.b(Integer.parseInt(stringArray[1])), false);
                continue;
            }
            if (stringArray[0].equals("cspeed")) {
                by = Integer.parseInt(stringArray[1]);
                g2.j = t.a[by];
                continue;
            }
            if (stringArray[0].equals("aspeed")) {
                by = Integer.parseInt(stringArray[1]);
                g2.M = t.b[by];
                continue;
            }
            if (stringArray[0].equals("turn")) {
                by = (byte)Integer.parseInt(stringArray[1]);
                g2.a(by);
                continue;
            }
            if (stringArray[0].equals("state")) {
                by = (byte)Integer.parseInt(stringArray[1]);
                g2.b(by);
                continue;
            }
            if (stringArray[0].equals("auto")) {
                by = (byte)Integer.parseInt(stringArray[1]);
                g2.o = by == 1;
                continue;
            }
            if (stringArray[0].equals("free")) {
                g2.k = !stringArray[1].equals("0");
                continue;
            }
            if (stringArray[0].equals("pause")) {
                ++this.a.a;
                continue;
            }
            if (stringArray[0].equals("continue")) {
                --this.a.a;
                continue;
            }
            if (stringArray[0].equals("action")) {
                g2.a((int)g2.E);
                continue;
            }
            if (!stringArray[0].equals("over")) continue;
            g2.E = g2.L;
            if (g2.o) {
                g2.b((byte)0);
            }
            g2.n = true;
        }
    }

    public final boolean a(g g2, int n2) {
        return true;
    }
}

