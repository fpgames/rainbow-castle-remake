/*
 * Decompiled with CFR 0.152.
 */
public final class m {
    private Object[] b;
    private int c;
    private int d;
    private int e;
    public int a;

    public m(int n2) {
        this.b = new Object[n2];
    }

    public m(Object[] objectArray) {
        this.b = objectArray;
        this.a = objectArray.length;
    }

    public final void a(Object object) {
        int n2 = (this.d + 1) % this.b.length;
        if (this.a < this.b.length) {
            this.b[this.d] = object;
            this.d = n2;
            ++this.a;
        }
    }

    public final Object a() {
        int n2 = (this.c + 1) % this.b.length;
        if (this.a > 0) {
            Object object = this.b[this.c];
            this.b[this.c] = null;
            this.c = n2;
            --this.a;
            return object;
        }
        return null;
    }

    public final Object a(int n2) {
        return this.b[(n2 + this.c) % this.b.length];
    }

    public final void b() {
        while (this.a() != null) {
        }
        this.a = 0;
        this.e = 0;
        this.d = 0;
        this.c = 0;
    }

    public final Object c() {
        Object object = this.b[this.c + this.e];
        this.e = (this.e + 1) % this.b.length;
        if (this.e > this.a - 1) {
            this.e = 0;
        }
        return object;
    }
}

