// Saves a downloaded Shangar picture to the iPhone's Photos (SatsangSpark.UI.PhotoGallery, Dress Up chunk 2.5B).
// Add-only access: Info.plist NSPhotoLibraryAddUsageDescription is added by Editor/IosPhotoPermission.cs.
// The file is read into memory before returning, so the caller may delete it at once. Untested until a Mac.
#import <UIKit/UIKit.h>

extern "C" bool _SatsangSpark_SaveImageToPhotos(const char* path)
{
    if (path == NULL) return false;
    NSString* file = [NSString stringWithUTF8String:path];
    NSData* data = [NSData dataWithContentsOfFile:file];
    if (data == nil) return false;
    UIImage* image = [UIImage imageWithData:data];
    if (image == nil) return false;
    UIImageWriteToSavedPhotosAlbum(image, nil, nil, nil);
    return true;
}
