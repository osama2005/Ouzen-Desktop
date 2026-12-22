// Render an exact periodic sequence as raw RGB frames, for FFmpeg.
#include <cmath>
#include <algorithm>
#include <cstdio>
int main() {
    constexpr int w = 1600, h = 900;
    static unsigned char frame[h][w][3];
    for (int n = 0; n < 240; n++) {
        double t = n * 6.28318530718 / 240;
        for (int x = 0; x < w; x++) {
            double u = double(x) / w;
            double curve[7];
            for (int j = 0; j < 7; j++)
                curve[j] = .56 + .19 * cos(4.9 * u + .48 * j + sin(t) * .49 - .75) +
                           .06 * sin(8 * u + .6 * j + t) + .03 * j;
            for (int y = 0; y < h; y++) {
                double v = double(y) / h, p = .28 * exp(-8 * (pow(u - .7, 2) + pow(v - .3, 2))), l = 0;
                for (int j = 0; j < 7; j++) {
                    double d = v - curve[j];
                    if (d > 0) {
                        p = (.12 + .84 * exp(-15 * d)) * (.78 + .22 * sin(u * 4 + t + .4 * j));
                        l = .48 * exp(-250 * d);
                    }
                }
                frame[y][x][0] = std::clamp(5 + 35 * p + 150 * l, 0., 255.);
                frame[y][x][1] = std::clamp(11 + 85 * p + 195 * l, 0., 255.);
                frame[y][x][2] = std::clamp(36 + 248 * p + 175 * l, 0., 255.);
            }
        }
        fwrite(frame, 1, sizeof frame, stdout);
    }
}
