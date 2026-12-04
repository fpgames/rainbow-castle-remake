/*
 * Decompiled with CFR 0.152.
 */
public final class b {
    public int a;

    public b() {
    }

    public b(int n2) {
        this.a = n2;
    }

    public final int hashCode() {
        return this.a;
    }

    public final boolean equals(Object object) {
        if (object instanceof b) {
            b b2 = (b)object;
            return b2.a == this.a;
        }
        return false;
    }
}

