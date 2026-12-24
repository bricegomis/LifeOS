import { afterRenderEffect, DestroyRef, ElementRef, inject, signal, untracked, type Signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { whenNearView } from './near-view'

/** Distance to the screen, in pixels, at which a picture is loaded: a fast scroll finds it ready. */
const AHEAD = 400

/**
 * Object URL of an image served by the API. The routes are authenticated, so the image is loaded as a
 * blob with the access token instead of an `<img src>` pointing at the API. Like `loading="lazy"`, it is
 * only asked for once the component comes near the screen: a long list does not load every picture at once.
 *
 * `source` returns the API path, or null when there is no image; every signal it reads (an id, a version
 * that changes when the image is replaced) reloads the image. A late answer for a former path is dropped,
 * and each object URL is released once replaced or when the component is destroyed.
 * Must be called in the injection context of the component that shows the image (a field or its constructor).
 */
export function authenticatedImageUrl(source: () => string | null): Signal<string | null> {
  const api = inject(LifeosApiService)
  const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement
  const url = signal<string | null>(null)
  let loadId = 0
  let near = false

  const release = () => {
    const current = untracked(url)
    if (current) URL.revokeObjectURL(current)
    url.set(null)
  }

  const load = async (path: string | null) => {
    const current = ++loadId
    release()
    if (!path) return
    try {
      const blob = await firstValueFrom(api.getBlob(path))
      if (current === loadId) url.set(URL.createObjectURL(blob))
    } catch {
      if (current === loadId) url.set(null)
    }
  }

  // After the render: the component must be on the page to know whether it is near the screen.
  afterRenderEffect(onCleanup => {
    const path = source()
    // Untracked: load() reads and writes `url`, which would otherwise rerun this effect forever.
    if (near || !path) { untracked(() => void load(path)); return }
    onCleanup(whenNearView(host, AHEAD, () => { near = true; void load(path) }))
  })
  inject(DestroyRef).onDestroy(() => { loadId++; release() })
  return url.asReadonly()
}
