// iOS "Reduce Motion" setting for SatsangSpark.UI.ReduceMotionSetting (Settings > Accessibility > Motion).
#import <UIKit/UIKit.h>

extern "C" bool _SatsangSpark_IsReduceMotionEnabled()
{
    return UIAccessibilityIsReduceMotionEnabled();
}
