/*
 * Decompiled with CFR 0.152.
 */
public final class f {
    private int[] b;
    public int a;

    public f(int n2) {
        this.b = new int[n2];
    }

    public final void a(int n2) {
        if (this.a < this.b.length - 1) {
            this.b[this.a++] = n2;
        }
    }

    public final int a() {
        if (this.a > 0) {
            return this.b[--this.a];
        }
        return 0;
    }

    public final int b() {
        if (this.a > 0) {
            return this.b[this.a - 1];
        }
        return 0;
    }

    public final int b(int n2) {
        return this.b[n2];
    }

    public final void c() {
        this.a = 0;
    }
}

