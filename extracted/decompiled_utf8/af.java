/*
 * Decompiled with CFR 0.152.
 */
public class af {
    public ad a;
    private int b;
    private boolean c;

    public af(ad ad2) {
        this.a = ad2;
    }

    public boolean b(g g2) {
        g2.q = (short)(g2.b / 16);
        g2.r = (short)(g2.c / 16);
        g2.u = g2.q;
        g2.v = g2.r;
        g2.s = g2.q;
        g2.t = g2.r;
        g2.y = false;
        g2.H = (byte)-1;
        g2.C = g2.f[g2.v * g2.d + g2.u];
        g2.f[g2.v * g2.d + g2.u] = (byte)(g2.h + 10);
        return false;
    }

    /*
     * Unable to fully structure code
     */
    public final boolean c(g var1_1) {
        block18: {
            block20: {
                block19: {
                    if (var1_1.y && (var1_1.B = (short)(var1_1.B - 1)) < 0) {
                        var1_1.y = false;
                        this.d(var1_1);
                    }
                    if (var1_1.y) break block18;
                    if (var1_1.F) {
                        this.e(var1_1);
                        var1_1.F = false;
                        return false;
                    }
                    if (var1_1.H != -1) {
                        var1_1.a(var1_1.H);
                        var1_1.H = (byte)-1;
                    }
                    var1_1.x = 0;
                    var1_1.w = 0;
                    this.b = -1;
                    if (var1_1.D <= 0) {
                        this.a(var1_1);
                        this.c = false;
                    }
                    if (var1_1.D <= 0) break block18;
                    var1_1.y = true;
                    var1_1.B = (short)(16 / var1_1.j - 1);
                    switch (var1_1.E) {
                        case 0: {
                            if (!this.a(var1_1, var1_1.u, var1_1.v - 1)) break;
                            var1_1.v = (short)(var1_1.v - 1);
                            var1_1.x = -var1_1.j;
                            break;
                        }
                        case 1: {
                            if (!this.a(var1_1, var1_1.u + 1, var1_1.v)) break;
                            var1_1.u = (short)(var1_1.u + 1);
                            v0 = var1_1;
                            v1 = var1_1.j;
                            ** GOTO lbl43
                        }
                        case 2: {
                            if (!this.a(var1_1, var1_1.u, var1_1.v + 1)) break;
                            var1_1.v = (short)(var1_1.v + 1);
                            var1_1.x = var1_1.j;
                            break;
                        }
                        case 3: {
                            if (!this.a(var1_1, var1_1.u - 1, var1_1.v)) break;
                            var1_1.u = (short)(var1_1.u - 1);
                            v0 = var1_1;
                            v1 = -var1_1.j;
lbl43:
                            // 2 sources

                            v0.w = v1;
                        }
                    }
                    if (var1_1.w == 0 && var1_1.x == 0) break block19;
                    var1_1.f[var1_1.t * var1_1.d + var1_1.s] = (byte)var1_1.C;
                    var1_1.C = var1_1.f[var1_1.v * var1_1.d + var1_1.u];
                    var1_1.f[var1_1.v * var1_1.d + var1_1.u] = (byte)(var1_1.h + 10);
                    var1_1.s = var1_1.u;
                    var1_1.t = var1_1.v;
                    break block20;
                }
                if (var1_1.E < 4 && this.a(var1_1, this.b)) break block18;
            }
            var1_1.D = (byte)(var1_1.D - 1);
        }
        if (this.c) {
            if (!var1_1.z && n.a() == var1_1.E) {
                var1_1.z = true;
            }
        } else {
            v2 = this.c = n.a() < 0;
        }
        if (var1_1.w != 0 || var1_1.x != 0) {
            var1_1.b += var1_1.w;
            var1_1.c += var1_1.x;
            return true;
        }
        return false;
    }

    public final boolean a(g g2, int n2, int n3) {
        if (n2 < 0 || n2 >= g2.d || n3 < 0 || n3 >= g2.e) {
            return false;
        }
        if (g2.k) {
            return true;
        }
        int n4 = n3 * g2.d + n2;
        if (g2.f[n4] >= 7) {
            this.b = g2.f[n4] - 10;
            return false;
        }
        return true;
    }

    public void a(g g2) {
    }

    public boolean a(g g2, int n2) {
        return false;
    }

    public void d(g g2) {
    }

    public final void e(g g2) {
        g2.H = g2.E;
        g2.a(g2.G);
        this.a.a(g2.g, false);
    }
}

