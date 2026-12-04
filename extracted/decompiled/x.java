/*
 * Decompiled with CFR 0.152.
 */
public final class x {
    public int a;
    public boolean b;
    public boolean c;
    public Object[] d;

    public x(int n2, boolean bl, boolean bl2, Object[] objectArray) {
        this.a = n2;
        this.b = bl;
        this.c = bl2;
        this.d = objectArray;
    }

    public final int hashCode() {
        return this.a;
    }

    public final boolean equals(Object object) {
        if (object instanceof x) {
            x x2 = (x)object;
            return x2.a == this.a;
        }
        return false;
    }
}

