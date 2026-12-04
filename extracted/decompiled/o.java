/*
 * Decompiled with CFR 0.152.
 */
public final class o {
    public ad a;
    private f b = new f(20);
    private f c = new f(20);
    private final String d = new String("><=&|!()#");
    private final byte[][] e = new byte[][]{{62, 62, 62, 62, 62, 60, 60, 62, 62}, {62, 62, 62, 62, 62, 60, 60, 62, 62}, {60, 60, 62, 60, 60, 60, 60, 62, 62}, {60, 60, 62, 62, 62, 60, 60, 62, 62}, {60, 60, 62, 62, 62, 60, 60, 62, 62}, {62, 62, 62, 62, 62, 62, 60, 62, 62}, {60, 60, 60, 60, 60, 60, 60, 61, 69}, {62, 62, 62, 62, 62, 62, 69, 62, 62}, {60, 60, 60, 60, 60, 60, 60, 69, 61}};
    private String f;
    private int g;
    private int h;

    public o(ad ad2) {
        this.a = ad2;
    }

    public final boolean a(String string) {
        this.f = string;
        this.g = 0;
        this.h = string.length() - 1;
        this.c.c();
        this.b.c();
        this.b.a(35);
        while (this.g <= this.h || this.b.b() != 35) {
            int n2 = this.g <= this.h ? (int)this.f.charAt(this.g) : 35;
            int n3 = this.d.indexOf(n2);
            if (n3 < 0) {
                this.c.a(this.a());
                continue;
            }
            switch (this.e[this.d.indexOf(this.b.b())][n3]) {
                case 60: {
                    this.b.a(n2);
                    ++this.g;
                    break;
                }
                case 61: {
                    this.b.a();
                    ++this.g;
                    break;
                }
                case 62: {
                    int n4 = this.b.a();
                    int n5 = 0;
                    if (n4 != 33) {
                        n5 = this.c.a();
                    }
                    int n6 = this.c.a();
                    switch (n4) {
                        case 62: {
                            n6 = n6 > n5 ? 1 : 0;
                            break;
                        }
                        case 60: {
                            n6 = n6 < n5 ? 1 : 0;
                            break;
                        }
                        case 61: {
                            n6 = n6 == n5 ? 1 : 0;
                            break;
                        }
                        case 38: {
                            n6 = n6 > 0 && n5 > 0 ? 1 : 0;
                            break;
                        }
                        case 124: {
                            n6 = n6 > 0 || n5 > 0 ? 1 : 0;
                            break;
                        }
                        case 33: {
                            n6 = n6 > 0 ? 0 : 1;
                        }
                    }
                    this.c.a(n6);
                    break;
                }
                case 69: {
                    return false;
                }
            }
        }
        return this.c.a() > 0;
    }

    /*
     * Handled impossible loop by duplicating code
     * Enabled aggressive block sorting
     */
    private int a() {
        int n2;
        block4: {
            char c2;
            block3: {
                n2 = this.g;
                if (!true) break block3;
                c2 = this.f.charAt(this.g);
                if (this.g > this.h) return this.a(this.f, n2, this.g);
                if (!(c2 >= 'a' && c2 <= 'z' || c2 >= 'A' && c2 <= 'Z' || c2 >= '0' && c2 <= '9' || c2 == '[' || c2 == ']' || c2 == ',')) break block4;
            }
            do {
                if (++this.g > this.h) {
                    return this.a(this.f, n2, this.g);
                }
                c2 = this.f.charAt(this.g);
                if (this.g > this.h) return this.a(this.f, n2, this.g);
            } while (c2 >= 'a' && c2 <= 'z' || c2 >= 'A' && c2 <= 'Z' || c2 >= '0' && c2 <= '9' || c2 == '[' || c2 == ']' || c2 == ',');
        }
        return this.a(this.f, n2, this.g);
    }

    private int a(String string, int n2, int n3) {
        if (string.indexOf("event[", n2) == n2) {
            int n4;
            if (a.c(n4 = ac.a(string, n2 += 6, n3 = string.indexOf(93, n2)))) {
                return 1;
            }
            return 0;
        }
        if (string.indexOf("item[", n2) == n2) {
            int n5;
            n3 = string.indexOf(93, n2 += 5);
            int n6 = string.indexOf(",", n2);
            int n7 = ac.a(string, n2, n6);
            if (a.b(n7, n5 = ac.a(string, n6 + 1, n3))) {
                return 1;
            }
            return 0;
        }
        if (string.indexOf("choice", n2) == n2) {
            return this.a.j;
        }
        if (string.indexOf("result", n2) == n2) {
            return this.a.l;
        }
        if (string.indexOf("money", n2) == n2) {
            return this.a.i;
        }
        return ac.a(string, n2, n3);
    }
}

