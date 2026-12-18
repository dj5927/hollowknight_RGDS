// SPDX-License-Identifier: MIT
using System;
internal static class HkLowerLayout
{
    internal const float Header=.145f;
    internal const float HeaderTextY=.068f, HeaderRuleY=.135f, TabAccentY=.121f;
    internal const float GridX=.197f, GridGapX=.303f, GridY=.233f,GridGapY=.199f,GridLabelOffset=.074f;
    internal const float GridIcon=.125f, DetailIconY=.236f,DetailIcon=.155f,DetailTitleY=.350f;
    internal const float PageY=.612f, FooterRuleY=.681f, FooterTitleY=.779f, FooterHintY=.899f;
    internal const float DetailRuleY=.414f, DetailBodyY=.642f, DetailBackY=.944f;
    internal const int None=-1,Previous=4,Next=5,Details=6,FirstCard=7;
    internal static int Hit(float x,float y,bool map,bool expanded)
    {
        if(float.IsNaN(x)||float.IsNaN(y)||x<0||x>1||y<0||y>1)return None;
        if(y<=Header)return Math.Min(3,(int)(x*4));
        if(map)return None;
        if(expanded)return y>.90f?Details:None;
        if(y>=.69f)return Details;
        if(y>=.575f)return x<.26f?Previous:x>.74f?Next:None;
        if(x<.047f||x>.954f||y<.16f||y>.558f)return None;
        int col=Math.Min(2,Math.Max(0,(int)((x-.049f)/.304f)));
        int row=y<.359f?0:1;
        return FirstCard+row*3+col;
    }
    internal static int Accumulate(float dy,float now,ref float accumulator,ref float previous)
    {
        if(float.IsNaN(dy)||float.IsNaN(now)||Math.Abs(dy)>.99f)return 0;
        if(now-previous>.25f||previous>now||accumulator*dy<0)accumulator=0;
        previous=now;
        accumulator+=dy;
        if(Math.Abs(accumulator)<.135f)return 0;
        int direction=accumulator<0?1:-1;
        accumulator=0;
        return direction;
    }
}
