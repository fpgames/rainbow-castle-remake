/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class p
extends u {
    private Vector e = new Vector();
    private Vector f = new Vector();
    private Vector g = new Vector();
    private Vector h = new Vector();
    private y i;
    private z j;
    private String k;
    private int l;
    private int m;
    private int n;
    private int[] o;
    private int[] p;
    private int[] q;

    public p(ad ad2) {
        super(ad2);
        short[][] sArrayArray = new short[4][];
        short[] sArray = new short[7];
        sArray[0] = 72;
        sArray[1] = 5;
        sArray[3] = 1;
        sArray[4] = 1;
        sArray[5] = -1;
        sArray[6] = -1;
        sArrayArray[0] = sArray;
        short[] sArray2 = new short[7];
        sArray2[0] = 54;
        sArray2[1] = 3;
        sArray2[3] = 1;
        sArray2[4] = 1;
        sArray2[5] = -1;
        sArray2[6] = -1;
        sArrayArray[1] = sArray2;
        short[] sArray3 = new short[7];
        sArray3[1] = 1;
        sArray3[5] = -1;
        sArray3[6] = -1;
        sArrayArray[2] = sArray3;
        short[] sArray4 = new short[7];
        sArray4[0] = 40;
        sArray4[1] = 4;
        sArray4[3] = 1;
        sArray4[4] = 1;
        sArray4[5] = -1;
        sArray4[6] = -1;
        sArrayArray[3] = sArray4;
        this.i = new y(new Vector[]{this.e, this.f, this.g, this.h}, sArrayArray);
        this.j = new z(0, 0, "无", "", 0, null, null);
        this.k = new String("在游戏中对人物和菜单的操作都统一如下|\\b向上：\\c方向键或２键|\\b向下：\\c方向键或５键|\\b向左：\\c方向键或４键|\\b向右：\\c方向键或６键|\\b确定：\\c左软键或１键|\\b取消：\\c右软键或３键||贴心设定|\\b奔跑：\\c双击方向键启动自动行走模式，按与运动方向相反的键退出||简乐互动旗下小组|ＮＰＣ．ｓｔｕｄｉｏ|倾力制作|ＷＷＷ．３ＧＮＰＣ．ＣＯＭ|ＷＡＰ．３ＧＮＰＣ．ＣＯＭ");
        this.o = new int[]{120, 30, 60};
        this.p = new int[]{30, 70, 120};
        this.q = new int[]{2, 4, 3};
        ac.a(this.e, new String[]{"新的故事", "继续游戏", "操作指南", "声音选项", "退出游戏"}, null, new int[]{-1, 1, 2, 3, -1});
        ac.a(this.f, new String[]{"记录一", "记录二", "记录三"}, null, null);
        this.g.addElement(this.j);
        ac.a(this.h, new String[]{"关闭", "较小", "中等", "较大"}, null, null);
    }

    public final void a(boolean bl) {
        if (bl) {
            a.a("/sprite/39.png", "cloud");
            a.a("/other/3.png", "title");
            ab.a().a("0.mid", -1);
            return;
        }
        ab.a().b();
        a.b("cloud");
        a.b("title");
    }

    public final void a() {
        int n2 = 0;
        while (n2 < this.o.length) {
            int n3 = n2;
            this.o[n3] = this.o[n3] - this.q[n2];
            if (this.o[n2] <= 0) {
                this.o[n2] = 352 + ac.a(10) * 10;
                this.p[n2] = ac.a(10) * 5 + 5 + n2 * 220 / 4;
                this.q[n2] = ac.a(4) + 2;
            }
            ++n2;
        }
        if (this.a.n.a()) {
            n2 = this.i.b();
            int n4 = this.i.a(this.i.a);
            int n5 = this.i.b(this.i.a);
            switch (n4) {
                case 0: {
                    if (n2 != 2) break;
                    if (n5 == 0) {
                        this.a.a(new String[]{"trigger", "0"}, false);
                    }
                    if (n5 == 3) {
                        this.i.a(3, q.c);
                    }
                    if (n5 != 4) break;
                    this.a.a();
                    return;
                }
                case 1: {
                    if (n2 != 2 || this.a.b(n5 + 1)) break;
                    this.a.a(-1, "无效存档", null, true);
                    return;
                }
                case 2: {
                    if (n.a(0) && this.n == 0) {
                        this.m = 1;
                        this.n = 3;
                    } else if (n.a(2) && this.n == 0) {
                        this.m = -1;
                        this.n = 3;
                    } else {
                        this.m = 0;
                    }
                    if (this.m != 0) {
                        ++this.n;
                        return;
                    }
                    this.n = 0;
                    return;
                }
                case 3: {
                    if (n2 != 2) break;
                    ab.a().a(n5 * 33);
                    q.c = n5;
                    this.i.b = 1;
                }
            }
        }
    }

    public final void a(Graphics graphics) {
        graphics.setClip(0, 0, 176, 220);
        graphics.setColor(2337791);
        graphics.fillRect(0, 0, 176, 220);
        d d2 = a.a("cloud");
        int n2 = 0;
        while (n2 < this.o.length) {
            d2.a(graphics, this.o[n2] - d2.a(), this.p[n2]);
            ++n2;
        }
        d2 = a.a("title");
        d2.a(graphics, (176 - d2.a()) / 2, -6);
        this.i.a(this, graphics);
    }

    public final boolean a(Graphics graphics, int n2) {
        int n3 = this.i.a(n2);
        if (n3 == 2) {
            ac.a(graphics, 5, 5, 166, 209, 3);
            graphics.setClip(5, 5, 160, 209);
            int n4 = ac.a(graphics, this.k, 5, 5 + this.l * 19 - 2 + 2, 160);
            if (this.n > 3) {
                this.l += this.m;
                if (this.l < 11 - n4) {
                    this.l = 11 - n4;
                }
                if (this.l > 0) {
                    this.l = 0;
                }
                this.n = 1;
            }
            graphics.setClip(0, 0, 176, 220);
            graphics.setColor(0x666666);
            graphics.fillRect(168, 5, 3, 209);
            graphics.setColor(0xAAAAAA);
            int n5 = -this.l * 209 / n4;
            int n6 = 2299 / n4;
            if (Math.abs(n5 + n6 - 209) < 2) {
                n6 = 209 - n5;
            }
            graphics.fillRect(168, 5 + n5, 3, n6);
            return true;
        }
        this.i.f += 46;
        return false;
    }
}

