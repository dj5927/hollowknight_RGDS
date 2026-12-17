// SPDX-License-Identifier: MIT
#define _GNU_SOURCE
#include "silk_panel.h"
#include <SDL2/SDL.h>
#include <SDL2/SDL_syswm.h>
#include <drm.h>
#include <drm_mode.h>
#include <errno.h>
#include <fcntl.h>
#include <glob.h>
#include <limits.h>
#include <linux/input.h>
#include <pthread.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/ioctl.h>
#include <sys/mman.h>
#include <unistd.h>
#include <xf86drm.h>
#include <xf86drmMode.h>

enum { MAX_TOUCH = 32, MAX_QUEUE = 256, BEGAN = 0, MOVED = 1, ENDED = 3, CANCELED = 4 };
typedef struct { int id, old, x, y, changed; } finger;
typedef struct { uint32_t handle, fb, pitch; size_t len; void *map; } buffer;
typedef struct { double data[5]; } touch;
static pthread_mutex_t mutex = PTHREAD_MUTEX_INITIALIZER;
static struct {
    int width, height, want, generation, visible, initialized;
    int fd, inputfd, slot, drop;
    int head, count;
    int dirty;
    int testing;
    uint32_t connector, crtc;
    SDL_Window *testwin;
    SDL_Renderer *renderer;
    SDL_Texture *texture;
    drmModeModeInfo mode;
    buffer buffers[2];
    uint32_t queued_fb;
    struct input_absinfo ax, ay;
    finger fingers[MAX_TOUCH];
    touch queue[MAX_QUEUE];
    uint8_t *staging;
} p = {.fd = -1, .inputfd = -1};

static int named_connector(const drmModeConnector *c, const char *n)
{
    char name[32];
    if (!c || c->connector_type != DRM_MODE_CONNECTOR_DSI) return 0;
    snprintf(name, sizeof name, "DSI-%u", c->connector_type_id);
    return !strcmp(n, name);
}

static int choose_kms(void *win)
{
#if defined(SDL_VIDEO_DRIVER_KMSDRM)
    SDL_SysWMinfo wm;
    SDL_VERSION(&wm.version);
    if (!SDL_GetWindowWMInfo(win, &wm) || wm.subsystem != SDL_SYSWM_KMSDRM ||
        wm.info.kmsdrm.drm_fd < 0) return -1;
    const char *bottom = getenv("BANANA_BOTTOM");
    const char *top = getenv("BANANA_TOP");
    if (bottom && !*bottom) bottom = NULL;
    if (!top || !*top) top = "DSI-2";
    if (bottom && !strcmp(top, bottom)) return -1;
    int fd = wm.info.kmsdrm.drm_fd;
    drmModeRes *r = drmModeGetResources(fd);
    if (!r) return -1;
    drmModeConnector *other = NULL, *main = NULL;
    int num_lower = 0;
    for (int i = 0; i < r->count_connectors; ++i) {
        drmModeConnector *c = drmModeGetConnector(fd, r->connectors[i]);

        if (named_connector(c, top)) main = c;
        else if (c && c->connector_type == DRM_MODE_CONNECTOR_DSI &&
                 c->connection == DRM_MODE_CONNECTED && c->count_modes &&
                 (!bottom || named_connector(c, bottom))) {
            ++num_lower;
            if (!other) other = c;
            else drmModeFreeConnector(c);
        } else if (c) drmModeFreeConnector(c);
    }
    if (num_lower != 1 || !main || !other || main->connection != DRM_MODE_CONNECTED ||
        other->connection != DRM_MODE_CONNECTED || !other->count_modes) goto out;
    /* Reuse the lower panel's existing CRTC when possible. Never select a
     * CRTC another connector is using, including the current top. */
    uint32_t used = 0, allowed = 0, existing = 0;
    for (int i = 0; i < r->count_connectors; ++i) {
        drmModeConnector *c = drmModeGetConnectorCurrent(fd, r->connectors[i]);
        if (c && c->connector_id != other->connector_id && c->encoder_id) {
            drmModeEncoder *e = drmModeGetEncoder(fd, c->encoder_id);
            if (e) {
                for (int j = 0; j < r->count_crtcs && j < 32; ++j)
                    if (r->crtcs[j] == e->crtc_id) used |= (1u << j);
                drmModeFreeEncoder(e);
            }
        }
        if (c) drmModeFreeConnector(c);
    }
    /* If SDL's top path has no mode yet, it is not safe to reserve the other CRTC. */
    drmModeEncoder *me = main->encoder_id ? drmModeGetEncoder(fd, main->encoder_id) : NULL;
    uint32_t main_crtc = me ? me->crtc_id : 0;
    if (me) drmModeFreeEncoder(me);
    if (!main_crtc) goto out;
    for (int i = 0; i < other->count_encoders; ++i) {
        drmModeEncoder *e = drmModeGetEncoder(fd, other->encoders[i]);
        if (!e) continue;
        allowed |= e->possible_crtcs;
        if (e->encoder_id == other->encoder_id) existing = e->crtc_id;
        drmModeFreeEncoder(e);
    }
    int chosen = -1;
    for (int i = 0; i < r->count_crtcs && i < 32; ++i) {
        if (r->crtcs[i] == main_crtc || !(allowed & (1u << i)) || (used & (1u << i))) continue;
        if (chosen < 0 || r->crtcs[i] == existing) chosen = i;
    }
    if (chosen < 0) goto out;
    int m = 0;
    for (int i = 0; i < other->count_modes; ++i)
        if (other->modes[i].type & DRM_MODE_TYPE_PREFERRED) { m = i; break; }
    if (other->modes[m].hdisplay < 16 || other->modes[m].hdisplay > 2048 ||
        other->modes[m].vdisplay < 16 || other->modes[m].vdisplay > 2048) goto out;
    p.crtc = r->crtcs[chosen]; p.connector = other->connector_id; p.mode = other->modes[m];
    p.width = p.mode.hdisplay; p.height = p.mode.vdisplay;
    p.fd = fd; /* borrowed; SDL remains responsible for closing it */
out:
    if (main) drmModeFreeConnector(main);
    if (other) drmModeFreeConnector(other);
    drmModeFreeResources(r);
    return p.fd >= 0 ? 0 : -1;
#else
    (void)win;
    return -1;
#endif
}

static void destroy_buffer(buffer *b)
{
    if (b->map && b->map != MAP_FAILED) munmap(b->map, b->len);
    if (b->fb) drmModeRmFB(p.fd, b->fb);
    if (b->handle) {
        struct drm_mode_destroy_dumb d = {.handle = b->handle};
        drmIoctl(p.fd, DRM_IOCTL_MODE_DESTROY_DUMB, &d);
    }
    *b = (buffer){0};
}

static int create_buffer(buffer *b)
{
    struct drm_mode_create_dumb c = {.width = (uint32_t)p.width, .height = (uint32_t)p.height, .bpp = 32};
    if (drmIoctl(p.fd, DRM_IOCTL_MODE_CREATE_DUMB, &c) != 0) return -1;
    b->handle = c.handle; b->pitch = c.pitch; b->len = c.size;
    if (drmModeAddFB(p.fd, c.width, c.height, 24, 32, c.pitch, c.handle, &b->fb) != 0) return -1;
    struct drm_mode_map_dumb m = {.handle = c.handle};
    if (drmIoctl(p.fd, DRM_IOCTL_MODE_MAP_DUMB, &m) != 0) return -1;
    b->map = mmap(NULL, b->len, PROT_READ | PROT_WRITE, MAP_SHARED, p.fd, m.offset);
    if (b->map == MAP_FAILED) return -1;
    memset(b->map, 0, b->len);
    return 0;
}

static void close_touch(void)
{
    if (p.inputfd >= 0) close(p.inputfd);
    p.inputfd = -1; p.count = p.head = 0; p.slot = p.drop = 0;
    for (int i = 0; i < MAX_TOUCH; ++i) p.fingers[i] = (finger){.id = -1, .old = -1};
}

static void open_touch(void)
{
    close_touch();
    const char *needle = getenv("BANANA_TOUCH");
    if (!needle || !*needle) needle = "fe5e0000.i2c";
    glob_t g;
    if (glob("/sys/class/input/event*", 0, NULL, &g) != 0) return;
    for (size_t i = 0; i < g.gl_pathc; ++i) {
        char resolved[PATH_MAX], dev[64];
        if (!realpath(g.gl_pathv[i], resolved) || !strstr(resolved, needle)) continue;
        const char *node = strrchr(g.gl_pathv[i], '/');
        if (!node || !*(++node)) continue;
        snprintf(dev, sizeof dev, "/dev/input/%s", node);
        int fd = open(dev, O_RDONLY | O_NONBLOCK | O_CLOEXEC);
        if (fd < 0) continue;
        struct input_absinfo slot;
        if (!ioctl(fd, EVIOCGABS(ABS_MT_SLOT), &slot) &&
            !ioctl(fd, EVIOCGABS(ABS_MT_POSITION_X), &p.ax) &&
            !ioctl(fd, EVIOCGABS(ABS_MT_POSITION_Y), &p.ay) &&
            p.ax.maximum > p.ax.minimum && p.ay.maximum > p.ay.minimum) {
            int clk = CLOCK_MONOTONIC;
            (void)ioctl(fd, EVIOCSCLOCKID, &clk);
            p.inputfd = fd; p.slot = slot.value;
            break;
        }
        close(fd);
    }
    globfree(&g);
    if (p.inputfd < 0) fprintf(stderr, "[silk-panel] lower touch not found (%s)\n", needle);
}

static double norm(int v, struct input_absinfo a)
{
    double f = ((double)v - a.minimum) / ((double)a.maximum - a.minimum);
    return f < 0.0 ? 0.0 : f > 1.0 ? 1.0 : f;
}

static int push(int id, int phase, double x, double y, double ms)
{
    if (p.count == MAX_QUEUE) {
        p.head = p.count = 0; ++p.generation;
        for (int i = 0; i < MAX_TOUCH; ++i) p.fingers[i].old = -1;
        return -1;
    }
    unsigned i = (unsigned)(p.head + p.count++) % MAX_QUEUE;
    p.queue[i] = (touch){{id, phase, x, y, ms}};
    return 0;
}

static void process_event(const struct input_event *e)
{
    if (e->type == EV_SYN && e->code == SYN_DROPPED) {
        p.drop = 1; p.head = p.count = 0; ++p.generation;
        for (int i = 0; i < MAX_TOUCH; ++i) p.fingers[i] = (finger){.id = -1, .old = -1};
        return;
    }
    if (e->type == EV_SYN && e->code == SYN_REPORT) {
        if (p.drop) { p.drop = 0; return; }
        for (int i = 0; i < MAX_TOUCH; ++i) {
            finger *f = &p.fingers[i];
            if (!f->changed && f->id == f->old) continue;
            double x = norm(f->x, p.ax), y = norm(f->y, p.ay);
            double ms = (double)e->time.tv_sec * 1000.0 + (double)e->time.tv_usec / 1000.0;
            if (f->old >= 0 && f->old != f->id && push(f->old, ENDED, x, y, ms) < 0) break;
            if (f->id >= 0 && push(f->id, f->old != f->id ? BEGAN : MOVED, x, y, ms) < 0) break;
            f->old = f->id; f->changed = 0;
        }
    }
    if (p.drop || e->type != EV_ABS) return;
    if (e->code == ABS_MT_SLOT) { p.slot = e->value; return; }
    if (p.slot < 0 || p.slot >= MAX_TOUCH) return;
    finger *f = &p.fingers[p.slot];
    if (e->code == ABS_MT_TRACKING_ID) f->id = e->value;
    else if (e->code == ABS_MT_POSITION_X) { f->x = e->value; f->changed = 1; }
    else if (e->code == ABS_MT_POSITION_Y) { f->y = e->value; f->changed = 1; }
}

static void read_touch(void)
{
    if (p.inputfd < 0) return;
    struct input_event events[32];
    for (int n = 0; n < 8; ++n) {
        ssize_t got = read(p.inputfd, events, sizeof events);
        if (got < 0 && errno == EINTR) continue;
        if (got <= 0) {
            if (!got || (errno != EAGAIN && errno != EWOULDBLOCK)) { close_touch(); ++p.generation; }
            break;
        }
        for (unsigned i = 0; i < (size_t)got / sizeof *events; ++i) process_event(&events[i]);
    }
}

static int show(void)
{
    if (p.testing) {
        close_touch();
        p.testwin = SDL_CreateWindow("Silksong companion QA", SDL_WINDOWPOS_UNDEFINED,
            SDL_WINDOWPOS_UNDEFINED, p.width, p.height, SDL_WINDOW_HIDDEN);
        if (!p.testwin) return -1;
        p.renderer = SDL_CreateRenderer(p.testwin, -1, SDL_RENDERER_SOFTWARE);
        if (!p.renderer) return -1;
        p.texture = SDL_CreateTexture(p.renderer, SDL_PIXELFORMAT_RGBA32, SDL_TEXTUREACCESS_STREAMING, p.width, p.height);
        if (!p.texture) return -1;
    } else {
        if (create_buffer(&p.buffers[0]) || create_buffer(&p.buffers[1])) return -1;
        if (drmModeSetCrtc(p.fd, p.crtc, p.buffers[0].fb, 0, 0, &p.connector, 1, &p.mode) != 0) return -1;
        p.visible = 1;
        open_touch();
    }
    p.visible = 1; ++p.generation;
    return 0;
}

static void hide(void)
{
    close_touch();
    if (p.testing) {
        if (p.texture) SDL_DestroyTexture(p.texture);
        if (p.renderer) SDL_DestroyRenderer(p.renderer);
        if (p.testwin) SDL_DestroyWindow(p.testwin);
        p.texture = NULL; p.renderer = NULL; p.testwin = NULL;
    } else if (p.fd >= 0) {
        if (p.visible) drmModeSetCrtc(p.fd, p.crtc, 0, 0, 0, NULL, 0, NULL);
        destroy_buffer(&p.buffers[0]); destroy_buffer(&p.buffers[1]);
    }
    if (p.visible) ++p.generation;
    p.visible = p.dirty = 0; p.queued_fb = 0;
}

static void to_xrgb(buffer *b)
{
    for (int y = 0; y < p.height; ++y) {
        const uint8_t *src = p.staging + (size_t)(p.height - 1 - y) * (size_t)p.width * 4;
        uint32_t *dst = (uint32_t *)((uint8_t *)b->map + (size_t)y * b->pitch);
        for (int x = 0; x < p.width; ++x, src += 4)
            dst[x] = 0xff000000u | (uint32_t)src[0] << 16 | (uint32_t)src[1] << 8 | src[2];
    }
}

static void present(void)
{
    if (p.testing) {
        SDL_UpdateTexture(p.texture, NULL, p.staging, p.width * 4);
        SDL_RenderCopyEx(p.renderer, p.texture, NULL, NULL, 0, NULL, SDL_FLIP_VERTICAL);
        SDL_RenderPresent(p.renderer); p.dirty = 0; return;
    }
    drmModeCrtc *c = drmModeGetCrtc(p.fd, p.crtc);
    if (!c) return;
    uint32_t active = c->buffer_id;
    drmModeFreeCrtc(c);
    if (p.queued_fb && active != p.queued_fb) return; /* kernel hasn't flipped yet */
    buffer *next = active == p.buffers[0].fb ? &p.buffers[1] : &p.buffers[0];
    to_xrgb(next);
    if (drmModePageFlip(p.fd, p.crtc, next->fb, 0, NULL) == 0) {
        p.queued_fb = next->fb; p.dirty = 0;
    } else if (errno != EBUSY) {
        fprintf(stderr, "[silk-panel] lower flip failed: %s\n", strerror(errno));
        hide(); p.initialized = p.want = 0;
    }
}

void silk_panel_init(void *primary_sdl_window)
{
    const char *mode = getenv("SILKSONG_DUALSCREEN");
    /* Never touch a leased panel or activate for another Unity game. */
    if (!mode || !*mode || !strcmp(mode, "off") || getenv("BANANA_DRM_LEASE_FD") || !primary_sdl_window) return;
    pthread_mutex_lock(&mutex);
    if (p.initialized) goto out;
#ifdef SILK_PANEL_TEST
    const char *test = getenv("SILKSONG_PANEL_TEST");
    if (test && !strcmp(test, "1")) { p.testing = 1; p.width = 64; p.height = 64; }
#endif
    if (!p.testing && choose_kms(primary_sdl_window)) goto out;
    p.staging = malloc((size_t)p.width * (size_t)p.height * 4);
    p.initialized = p.staging != NULL;
out:
    pthread_mutex_unlock(&mutex);
}

int silk_panel_open(int *width, int *height)
{
    pthread_mutex_lock(&mutex);
    int okay = p.initialized && width && height;
    if (okay) { *width = p.width; *height = p.height; p.want = 1; }
    pthread_mutex_unlock(&mutex);
    return okay;
}

int silk_panel_frame(const void *rgba, int width, int height)
{
    if (!rgba) return 0;
    /* Never block Unity waiting on modesetting, touch IO or a copy. The
     * companion image is allowed to drop while the primary game continues. */
    if (pthread_mutex_trylock(&mutex)) return 0;
    int okay = p.visible && p.want && width == p.width && height == p.height;
    if (okay) { memcpy(p.staging, rgba, (size_t)width * (size_t)height * 4); p.dirty = 1; }
    pthread_mutex_unlock(&mutex);
    return okay;
}

int silk_panel_poll(double *out, int capacity)
{
    if (!out || capacity < 4) return 0;
    if (pthread_mutex_trylock(&mutex)) return -1;
    int n = 4;
    out[0] = p.generation; out[1] = p.width; out[2] = p.height; out[3] = p.visible;
    while (p.count && capacity - n >= 5) {
        memcpy(out + n, p.queue[p.head].data, 5 * sizeof(double));
        p.head = (p.head + 1) % MAX_QUEUE; --p.count; n += 5;
    }
    pthread_mutex_unlock(&mutex);
    return n;
}

void silk_panel_close(void)
{
    pthread_mutex_lock(&mutex);
    p.want = 0;
    pthread_mutex_unlock(&mutex);
}

void silk_panel_pump(void)
{
    pthread_mutex_lock(&mutex);
    if (!p.initialized) goto out;
    if (!p.want) { if (p.visible) hide(); goto out; }
    if (!p.visible && show()) {
        fprintf(stderr, "[silk-panel] couldn't bring up lower display: %s / %s\n", strerror(errno), SDL_GetError());
        hide(); p.initialized = p.want = 0; goto out;
    }
    if (p.dirty) present();
    if (p.visible) read_touch();
out:
    pthread_mutex_unlock(&mutex);
}

void silk_panel_shutdown(void)
{
    pthread_mutex_lock(&mutex);
    hide(); free(p.staging); p.staging = NULL;
    p.initialized = p.want = p.testing = 0; p.fd = -1;
    pthread_mutex_unlock(&mutex);
}
