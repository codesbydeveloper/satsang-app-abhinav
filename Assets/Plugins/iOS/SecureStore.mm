// Keychain storage for SatsangSpark.Core.IosKeychainStore (refresh token, queued daily time).
// Generic-password items, service "<bundle id>.secure", readable after the first unlock, on this device only (never in
// iCloud Keychain or a backup to another phone). UNTESTED: needs a Mac with Xcode and an iPhone.
// Only __bridge casts (valid with and without ARC) and CF memory handled by hand.
#import <Foundation/Foundation.h>
#import <Security/Security.h>
#include <stdlib.h>
#include <string.h>

static NSMutableDictionary* SatsangSpark_Query(const char* name)
{
    NSString* bundle = [[NSBundle mainBundle] bundleIdentifier] ?: @"org.loyadham.satsangspark";
    NSMutableDictionary* query = [NSMutableDictionary dictionary];
    query[(__bridge id)kSecClass] = (__bridge id)kSecClassGenericPassword;
    query[(__bridge id)kSecAttrService] = [bundle stringByAppendingString:@".secure"];
    if (name != NULL) query[(__bridge id)kSecAttrAccount] = [NSString stringWithUTF8String:name];
    return query;
}

extern "C" bool _SatsangSpark_SecureSet(const char* name, const char* value)
{
    if (name == NULL || value == NULL) return false;
    NSMutableDictionary* query = SatsangSpark_Query(name);
    SecItemDelete((__bridge CFDictionaryRef)query);
    query[(__bridge id)kSecValueData] = [NSData dataWithBytes:value length:strlen(value)];
    query[(__bridge id)kSecAttrAccessible] = (__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly;
    return SecItemAdd((__bridge CFDictionaryRef)query, NULL) == errSecSuccess;
}

// Returns a malloc'd UTF-8 copy (the C# marshaller frees it), or NULL when there is no value.
extern "C" char* _SatsangSpark_SecureGet(const char* name)
{
    if (name == NULL) return NULL;
    NSMutableDictionary* query = SatsangSpark_Query(name);
    query[(__bridge id)kSecReturnData] = @YES;
    query[(__bridge id)kSecMatchLimit] = (__bridge id)kSecMatchLimitOne;
    CFTypeRef result = NULL;
    if (SecItemCopyMatching((__bridge CFDictionaryRef)query, &result) != errSecSuccess || result == NULL) return NULL;
    CFIndex length = CFDataGetLength((CFDataRef)result);
    char* copy = (char*)malloc((size_t)length + 1);
    if (copy != NULL)
    {
        memcpy(copy, CFDataGetBytePtr((CFDataRef)result), (size_t)length);
        copy[length] = '\0';
    }
    CFRelease(result);
    return copy;
}

extern "C" bool _SatsangSpark_SecureDelete(const char* name)
{
    if (name == NULL) return false;
    OSStatus status = SecItemDelete((__bridge CFDictionaryRef)SatsangSpark_Query(name));
    return status == errSecSuccess || status == errSecItemNotFound;
}

extern "C" bool _SatsangSpark_SecureClear()
{
    OSStatus status = SecItemDelete((__bridge CFDictionaryRef)SatsangSpark_Query(NULL));
    return status == errSecSuccess || status == errSecItemNotFound;
}
