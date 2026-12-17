// SPDX-License-Identifier: MIT
#include <SDL2/SDL.h>
#include <SDL2/SDL_syswm.h>
#include <xf86drmMode.h>
#include <assert.h>
SDL_bool fixture_wm(SDL_Window *, SDL_SysWMinfo *);

drmModeResPtr fixture_res(int);

drmModeConnectorPtr fixture_conn(int, uint32_t);

drmModeEncoderPtr fixture_enc(int, uint32_t);

void fixture_free_conn(drmModeConnectorPtr);

void fixture_free_res(drmModeResPtr);

void fixture_free_enc(drmModeEncoderPtr);

#define SDL_GetWindowWMInfo fixture_wm
#define drmModeGetResources fixture_res
#define drmModeGetConnector fixture_conn
#define drmModeGetConnectorCurrent fixture_conn
#define drmModeGetEncoder fixture_enc
#define drmModeFreeConnector fixture_free_conn
#define drmModeFreeResources fixture_free_res
#define drmModeFreeEncoder fixture_free_enc
#include "../native/silk_panel.c"

static drmModeConnector cc[4];
static drmModeEncoder en[4];
static uint32_t connector_ids[] = {100, 101, 102, 103}, crtc_ids[] = {50, 51, 52};
static uint32_t encoder_ids[] = {200, 201, 202, 203};
static drmModeModeInfo modes[] = {
    {.hdisplay=640,.vdisplay=480,.type=DRM_MODE_TYPE_PREFERRED},
    {.hdisplay=1024,.vdisplay=768,.type=DRM_MODE_TYPE_PREFERRED},
};
static drmModeRes rr = {.count_connectors=4,.connectors=connector_ids,.count_crtcs=3,.crtcs=crtc_ids};
SDL_bool fixture_wm(SDL_Window *w, SDL_SysWMinfo *m)
{ (void)w; m->subsystem = SDL_SYSWM_KMSDRM; m->info.kmsdrm.drm_fd=29; return SDL_TRUE; }
drmModeResPtr fixture_res(int fd) { assert(fd == 29); return &rr; }
drmModeConnectorPtr fixture_conn(int fd, uint32_t id)
{ assert(fd == 29 && id >= 100 && id <= 103); return &cc[id-100]; }
drmModeEncoderPtr fixture_enc(int fd, uint32_t id)
{ assert(fd == 29 && id >= 200 && id <= 203); return &en[id-200]; }
void fixture_free_conn(drmModeConnectorPtr c) { (void)c; }
void fixture_free_res(drmModeResPtr r) { (void)r; }
void fixture_free_enc(drmModeEncoderPtr e) { (void)e; }

static void setup(void)
{
    for (int i=0;i<4;i++) {
        cc[i]=(drmModeConnector){.connector_id=connector_ids[i],
            .encoder_id=encoder_ids[i], .connector_type=DRM_MODE_CONNECTOR_DSI,
            .connector_type_id=i+1, .connection=DRM_MODE_DISCONNECTED,
            .count_encoders=1,.encoders=&encoder_ids[i], .count_modes=1, .modes=&modes[i%2]};
        en[i]=(drmModeEncoder){.encoder_id=encoder_ids[i],.crtc_id=i<3?crtc_ids[i]:0,.possible_crtcs=i<3?1u<<i:0};
    }
    cc[0].connection=cc[1].connection=cc[3].connection=DRM_MODE_CONNECTED;
    cc[3].connector_type=DRM_MODE_CONNECTOR_HDMIA;
    unsetenv("BANANA_TOP");
    unsetenv("BANANA_BOTTOM");
}

int main(void)
{
    setup();
    assert(choose_kms((void*)1)==0 && p.fd == 29 && p.connector==100 && p.crtc==50 && p.width==640);
    p.fd=-1;
    // Alternate board layout and connector ordering, and prefer the live bottom CRTC.
    cc[0].connection=DRM_MODE_DISCONNECTED;
    cc[2].connection=DRM_MODE_CONNECTED; cc[2].modes=&modes[1];
    en[2].possible_crtcs = 7;
    assert(choose_kms((void*)1)==0 && p.connector==102 && p.crtc==52 && p.width==1024);
    p.fd=-1;
    cc[0].connection=DRM_MODE_CONNECTED; assert(choose_kms((void*)1)<0);
    setenv("BANANA_BOTTOM","DSI-3",1); assert(choose_kms((void*)1)==0 && p.crtc==52);
    p.fd=-1; setenv("BANANA_BOTTOM","DSI-2",1); assert(choose_kms((void*)1)<0);
    p.fd=-1; setenv("BANANA_BOTTOM","HDMI-A-4",1); assert(choose_kms((void*)1)<0);
    p.fd=-1; unsetenv("BANANA_BOTTOM");
    cc[0].connection=DRM_MODE_DISCONNECTED;
    en[2].possible_crtcs=2; assert(choose_kms((void*)1)<0);
    en[2].possible_crtcs=4; en[3].crtc_id=52; assert(choose_kms((void*)1)<0);
    en[3].crtc_id=0; en[1].crtc_id=0; assert(choose_kms((void*)1)<0);
    puts("Connector selection PASS: DSI-1/3, DS/Plus resolutions, HDMI/ambiguous/top CRTC exclusions.");
}
