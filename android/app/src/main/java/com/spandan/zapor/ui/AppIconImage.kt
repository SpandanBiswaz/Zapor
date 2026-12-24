package com.spandan.zapor.ui

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.drawable.BitmapDrawable
import android.graphics.drawable.Drawable
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Apps
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.spandan.zapor.ui.theme.ZaporColors

/**
 * Renders the real launcher icon for [packageName] using the in-memory cache in
 * [PermissionsHelper.loadAppIcon], falling back to a subtle placeholder icon if unavailable.
 */
@Composable
fun AppIconImage(
    packageName: String,
    contentDescription: String?,
    size: Dp = 28.dp,
    cornerRadius: Dp = 6.dp,
    modifier: Modifier = Modifier
) {
    val context = LocalContext.current
    val bitmap = remember(packageName) {
        val drawable = PermissionsHelper.loadAppIcon(context, packageName)
        drawable?.toSafeBitmap()?.asImageBitmap()
    }

    if (bitmap != null) {
        Image(
            bitmap = bitmap,
            contentDescription = contentDescription,
            contentScale = ContentScale.Fit,
            modifier = modifier
                .size(size)
                .clip(RoundedCornerShape(cornerRadius))
        )
    } else {
        Box(
            modifier = modifier
                .size(size)
                .clip(RoundedCornerShape(cornerRadius))
                .background(ZaporColors.SurfaceElevated),
            contentAlignment = Alignment.Center
        ) {
            Icon(
                imageVector = Icons.Rounded.Apps,
                contentDescription = contentDescription,
                tint = ZaporColors.TextSecondary,
                modifier = Modifier.size(size * 0.6f)
            )
        }
    }
}

private fun Drawable.toSafeBitmap(maxSizePx: Int = 96): Bitmap {
    if (this is BitmapDrawable && bitmap != null && !bitmap.isRecycled) {
        return bitmap
    }
    val width = if (intrinsicWidth > 0) intrinsicWidth.coerceAtMost(maxSizePx) else maxSizePx
    val height = if (intrinsicHeight > 0) intrinsicHeight.coerceAtMost(maxSizePx) else maxSizePx
    val bmp = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888)
    val canvas = Canvas(bmp)
    setBounds(0, 0, canvas.width, canvas.height)
    draw(canvas)
    return bmp
}
