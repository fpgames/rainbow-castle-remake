/*
 * Decompiled with CFR 0.152.
 */
public final class aa {
    private Object[] a;
    private Object[] b;

    public aa(Object[] objectArray, Object[] objectArray2) {
        this.a = objectArray;
        this.b = objectArray2;
    }

    public final Object[] a(int n2, int n3) {
        int n4 = 0;
        while (n4 < this.a.length) {
            short[] sArray = (short[])this.a[n4];
            if (sArray[0] == n2 && sArray[1] == n3) {
                return this.b;
            }
            ++n4;
        }
        return null;
    }
}

