// The FileProvider of the Dress Up share fallback (SatsangSpark.UI.PhotoGallery): its own class name, so it can never
// clash with another library's androidx FileProvider in the merged manifest. Paths: res/xml/satsang_share_paths.xml.
package org.loyadham.satsangspark.share;

import androidx.core.content.FileProvider;

public class SatsangShareProvider extends FileProvider {
}
