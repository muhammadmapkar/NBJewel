// Role: The live try-on (/try/:id?parts=necklace,earrings). Opens the phone camera (front by
// default, flip button), finds the face with MediaPipe in the browser, and draws the chosen
// pieces of the design on the video with 3D effects (jewelry-renderer.ts): real-scale swing in
// two directions, turning with the head, hiding behind the face, room light and soft shadows.
// Chips switch pieces of a set on and off, a strip switches designs without closing the camera,
// and the price with "Add to bag" stays in reach. The shutter saves the canvas as a photo.
// No video leaves the phone. Friendly messages for no https, camera blocked, no camera, camera
// busy, model load failure, and no face found.

import { Component, ElementRef, NgZone, OnDestroy, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { combineLatest } from 'rxjs';
import { KIND_LABELS, PieceKind, Product, parseParts } from '../catalog/catalog.models';
import { CatalogService } from '../catalog/catalog.service';
import { LandmarkTracker, createTracker } from '../tryon/landmark-tracker';
import { StoreService } from '../catalog/store.service';
import { JewelryRenderer, PieceImages } from '../tryon/jewelry-renderer';
import { DEFAULT_TUNE, LandmarkSmoother, Tune } from '../tryon/overlay-math';
import { Point3, toPixels3 } from '../tryon/pose';
import { EARRING_KEYS, NECKLACE_KEYS, TUNE_RANGES, clearTune, loadTune, saveTune } from '../tryon/tuning';

type Phase = 'loading' | 'running' | 'missing' | 'insecure' | 'denied' | 'nocamera' | 'busy' | 'modelerror' | 'error';
type Facing = 'user' | 'environment';

// Panel groups for the temporary "?tune=1" sliders.
const TUNE_GROUPS = [{ title: 'Necklaces', keys: NECKLACE_KEYS }, { title: 'Earrings', keys: EARRING_KEYS }];

// Without a face for this long, the jewelry is hidden (so it never floats where the face was),
// and a little later the hint shows. Time based, so slow cameras behave the same.
const HIDE_AFTER_MS = 250;
const HINT_AFTER_MS = 700;

@Component({
  selector: 'ct-tryon', standalone: true, imports: [RouterLink],
  template: `
    <main class="stage">
      <video #video playsinline muted autoplay aria-hidden="true"></video>
      <canvas #canvas [class.hidden]="phase() !== 'running'" aria-label="Camera with jewelry"></canvas>

      <header class="top">
        <a class="round" [routerLink]="catalog.link()" aria-label="Back to designs" [queryParams]="catalog.linkParams()">‹</a>
        <div class="title"><span class="serif">{{ product()?.name ?? 'Try-On' }}</span></div>
        <button type="button" class="round" (click)="flip()" [disabled]="phase() !== 'running'" aria-label="Switch camera">⟲</button>
      </header>

      @if (tuneOn()) {
        <aside class="tune" aria-label="Try-on tuning">
          <button type="button" class="tune-head" (click)="tuneOpen.set(!tuneOpen())" [attr.aria-expanded]="tuneOpen()">Tuning {{ tuneOpen() ? '▾' : '▸' }}</button>
          @if (tuneOpen()) {
            @for (g of tuneGroups; track g.title) {
              <h3>{{ g.title }}</h3>
              @for (k of g.keys; track k) {
                <label class="tune-row">
                  <span>{{ ranges[k].label }} <b>{{ tune()[k] }}</b></span>
                  <input type="range" [min]="ranges[k].min" [max]="ranges[k].max" [step]="ranges[k].step" [value]="tune()[k]" (input)="setTune(k, $event)" />
                </label>
              }
            }
            <div class="tune-buttons">
              <button type="button" (click)="saveTuning()">Save</button>
              <button type="button" (click)="resetTuning()">Reset</button>
            </div>
            @if (tuneJson(); as json) { <textarea readonly rows="6" [value]="json" (focus)="$any($event.target).select()"></textarea> }
          }
        </aside>
      }

      @switch (phase()) {
        @case ('loading') { <div class="panel"><div class="spinner" aria-hidden="true"></div><p>Opening the camera. Allow it when your phone asks.</p></div> }
        @case ('missing') { <div class="panel"><p>This design is not available.</p><a class="btn" [routerLink]="catalog.link()" [queryParams]="catalog.linkParams()">See all designs</a></div> }
        @case ('insecure') { <div class="panel"><p>The camera only works on a secure (https) link.</p></div> }
        @case ('denied') { <div class="panel"><p>Camera access is blocked. Allow the camera for this site in your browser settings, then try again.</p><button type="button" class="btn" (click)="restart()">Try again</button></div> }
        @case ('nocamera') { <div class="panel"><p>No camera was found on this device.</p><a class="btn" [routerLink]="catalog.link()" [queryParams]="catalog.linkParams()">Back to designs</a></div> }
        @case ('busy') { <div class="panel"><p>The camera is in use by another app. Close it and try again.</p><button type="button" class="btn" (click)="restart()">Try again</button></div> }
        @case ('modelerror') { <div class="panel"><p>The try-on could not load. Check your internet connection and try again.</p><button type="button" class="btn" (click)="restart()">Try again</button></div> }
        @case ('error') { <div class="panel"><p>Something went wrong with the camera.</p><button type="button" class="btn" (click)="restart()">Try again</button></div> }
        @case ('running') { @if (searching()) { <div class="hint" role="status">Face the camera, with your ears and neck in view</div> } }
      }

      <section class="dock">
        @if (product(); as p) {
          @if (p.kinds.length > 1) {
            <div class="parts" role="group" aria-label="Pieces to wear">
              @for (k of p.kinds; track k) {
                <button type="button" class="pchip" [class.on]="parts().includes(k)" [attr.aria-pressed]="parts().includes(k)" (click)="togglePart(k)">{{ label(k) }}</button>
              }
            </div>
          }
        }
        @if (product(); as p) {
          <div class="buy">
            @if (catalog.showPrices()) { <span class="buy-price">{{ catalog.money(catalog.price(p).total) }}</span> }
            @if (catalog.actionEnabled('bag')) { <button type="button" class="buy-btn" (click)="store.addToBag(p.id)" [disabled]="store.inBag(p.id)">{{ store.inBag(p.id) ? 'In your bag' : 'Add to bag' }}</button> }
          </div>
        }
        <div class="controls">
          <div class="strip" aria-label="Other designs">
            @for (o of catalog.tryOnProducts(); track o.id) {
              <button type="button" class="thumb" [class.on]="o.id === product()?.id" (click)="switchTo(o)" [attr.aria-label]="'Wear ' + o.name">
                <img [src]="catalog.url(o.card)" alt="" />
              </button>
            }
          </div>
          <button type="button" class="shutter" (click)="snapshot()" [disabled]="phase() !== 'running'" aria-label="Take a photo"></button>
        </div>
      </section>
    </main>

    @if (photoUrl(); as url) {
      <div class="backdrop">
        <div class="dialog" role="dialog" aria-modal="true" aria-label="Your photo">
          <img [src]="url" alt="Your try-on photo" />
          <div class="buttons">
            <a class="btn" [href]="url" [download]="photoName">Save photo</a>
            @if (canShare()) { <button type="button" class="btn ghost" (click)="share()">Share</button> }
            <button type="button" class="btn ghost" (click)="closePhoto()">Retake</button>
          </div>
        </div>
      </div>
    }
  `,
  styles: [`
    :host { display: block; height: 100vh; height: 100dvh; background: var(--night); color: #fff; overflow: hidden; }
    .stage { position: relative; height: 100%; display: grid; place-items: center; }
    video { position: absolute; width: 1px; height: 1px; opacity: 0; pointer-events: none; }
    canvas { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
    canvas.hidden { visibility: hidden; }
    .top { position: absolute; top: 0; left: 0; right: 0; display: flex; align-items: center; gap: 10px; padding: calc(10px + env(safe-area-inset-top)) 12px 18px; background: linear-gradient(rgba(0,0,0,0.55), transparent); z-index: 2; }
    .title { flex: 1; min-width: 0; text-align: center; font-size: 20px; font-weight: 600; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .round { width: 42px; height: 42px; flex: none; display: grid; place-items: center; border: 0; border-radius: 50%; background: rgba(255,255,255,0.16); color: #fff; font-size: 24px; line-height: 1; text-decoration: none; backdrop-filter: blur(6px); }
    .round:disabled { opacity: 0.4; }
    .panel { position: relative; z-index: 3; max-width: 320px; margin: 16px; padding: 22px; border-radius: var(--radius); background: var(--ivory); color: var(--ink); text-align: center; display: grid; gap: 14px; justify-items: center; }
    .panel p { margin: 0; line-height: 1.5; }
    .spinner { width: 34px; height: 34px; border-radius: 50%; border: 4px solid var(--gold-soft); border-top-color: var(--maroon); animation: spin 1s linear infinite; }
    @keyframes spin { to { transform: rotate(360deg); } }
    .tune { position: absolute; top: calc(64px + env(safe-area-inset-top)); right: 8px; z-index: 4; width: min(230px, 62vw); max-height: 55dvh; overflow-y: auto; padding: 8px 10px; border-radius: 12px; background: rgba(0,0,0,0.55); font-size: 12px; backdrop-filter: blur(4px); }
    .tune h3 { margin: 8px 0 2px; font-size: 12px; color: var(--gold); }
    .tune-head { width: 100%; padding: 4px 0; border: 0; background: none; color: #fff; font-weight: 600; font-size: 13px; text-align: left; }
    .tune-row { display: block; margin-top: 4px; }
    .tune-row span { display: flex; justify-content: space-between; gap: 6px; }
    .tune-row input { width: 100%; margin: 2px 0 0; }
    .tune-buttons { display: flex; gap: 8px; margin-top: 8px; }
    .tune-buttons button { flex: 1; min-height: 34px; border: 0; border-radius: 8px; background: var(--ivory); color: var(--maroon); font-weight: 600; }
    .tune textarea { width: 100%; margin-top: 8px; font: 11px monospace; }
    .hint { position: absolute; top: calc(70px + env(safe-area-inset-top)); left: 50%; transform: translateX(-50%); z-index: 2; max-width: 90%; padding: 8px 14px; border-radius: 999px; background: rgba(0,0,0,0.6); font-size: 13px; font-weight: 500; text-align: center; }
    .dock { position: absolute; left: 0; right: 0; bottom: 0; z-index: 2; padding: 26px 0 calc(14px + env(safe-area-inset-bottom)); background: linear-gradient(transparent, rgba(0,0,0,0.65) 35%); }
    .parts { display: flex; justify-content: center; gap: 8px; padding: 0 12px 12px; flex-wrap: wrap; }
    .pchip { min-height: 34px; padding: 0 14px; border-radius: 999px; border: 1px solid rgba(255,255,255,0.5); background: rgba(0,0,0,0.25); color: #fff; font-size: 13px; font-weight: 500; }
    .pchip.on { background: var(--gold); border-color: var(--gold); }
    .buy { display: flex; align-items: center; justify-content: center; gap: 10px; padding: 0 12px 10px; }
    .buy-price { font-weight: 600; font-size: 15px; }
    .buy-btn { min-height: 34px; padding: 0 14px; border-radius: 999px; border: 0; background: var(--ivory); color: var(--maroon); font-weight: 600; font-size: 13px; }
    .buy-btn:disabled { opacity: 0.75; }
    .controls { position: relative; display: flex; align-items: center; height: 84px; }
    .strip { display: flex; gap: 10px; overflow-x: auto; padding: 0 16px 0 calc(50% + 50px); scrollbar-width: none; align-items: center; height: 100%; width: 100%; }
    .strip::-webkit-scrollbar { display: none; }
    .thumb { flex: none; width: 56px; height: 56px; padding: 4px; border-radius: 14px; border: 2px solid transparent; background: rgba(255,253,249,0.92); }
    .thumb.on { border-color: var(--gold); }
    .thumb img { width: 100%; height: 100%; object-fit: contain; }
    .shutter { position: absolute; left: 50%; top: 50%; transform: translate(-50%, -50%); width: 74px; height: 74px; border-radius: 50%; border: 5px solid #fff; background: var(--maroon); box-shadow: 0 4px 18px rgba(0,0,0,0.4); }
    .shutter:active { transform: translate(-50%, -50%) scale(0.94); }
    .shutter:disabled { opacity: 0.5; }
    .backdrop { position: fixed; inset: 0; z-index: 10; display: grid; place-items: center; padding: 16px; background: rgba(10,6,5,0.85); }
    .dialog { width: 100%; max-width: 420px; padding: 14px; border-radius: var(--radius); background: var(--ivory); display: grid; gap: 12px; }
    .dialog img { width: 100%; max-height: 65vh; object-fit: contain; border-radius: 10px; }
    .buttons { display: flex; gap: 8px; flex-wrap: wrap; justify-content: center; }
    .buttons .btn { min-height: 44px; flex: 1; }
  `]
})
export class TryonPage implements OnDestroy {
  readonly catalog = inject(CatalogService);
  readonly store = inject(StoreService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly zone = inject(NgZone);
  private readonly videoRef = viewChild.required<ElementRef<HTMLVideoElement>>('video');
  private readonly canvasRef = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');

  private readonly productId = signal('');
  readonly product = computed(() => this.catalog.products().find(p => p.id === this.productId()));
  readonly parts = signal<PieceKind[]>([]);
  readonly phase = signal<Phase>('loading');
  readonly searching = signal(false);
  readonly facing = signal<Facing>('user');
  readonly photoUrl = signal<string | null>(null);
  readonly canShare = signal(false);
  // Temporary tuning: saved values always apply, the panel only shows with "?tune=1".
  readonly tune = signal<Tune>(loadTune());
  readonly tuneOn = signal(false);
  readonly tuneOpen = signal(true);
  readonly tuneJson = signal('');
  readonly tuneGroups = TUNE_GROUPS;
  readonly ranges = TUNE_RANGES;
  photoName = 'nbjewel-tryon.jpg';

  private stream: MediaStream | null = null;
  private tracker: LandmarkTracker | null = null;
  private images: PieceImages = {};
  private imagesFor = '';
  private selectionFor = '';
  private photoBlob: Blob | null = null;
  private readonly smoother = new LandmarkSmoother<Point3>();
  private readonly renderer = new JewelryRenderer();
  private frame = 0;
  private lastVideoTime = -1;
  private lastFrameAt = 0;
  private lastSeenAt = 0;
  private landmarks: Point3[] | null = null;
  private destroyed = false;
  private run = 0;
  private cameraStarted = false;

  private readonly partsQuery = signal<string | null>(null);

  constructor() {
    this.catalog.load();
    combineLatest([this.route.paramMap, this.route.queryParamMap]).pipe(takeUntilDestroyed()).subscribe(([params, query]) => {
      this.productId.set(params.get('id') ?? '');
      this.partsQuery.set(query.get('parts'));
      this.tuneOn.set(query.get('tune') === '1');
    });
    // Runs when the catalog arrives, the design changes, or the chosen pieces change.
    effect(() => {
      this.catalog.state();
      this.productId();
      this.partsQuery();
      untracked(() => this.applyProduct());
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.stopCamera();
    this.tracker?.close();
    this.tracker = null;
    this.closePhoto();
  }

  label(kind: PieceKind): string { return KIND_LABELS[kind]; }

  togglePart(kind: PieceKind): void {
    const now = this.parts();
    const next = now.includes(kind) ? now.filter(k => k !== kind) : [...now, kind];
    if (!next.length) return; // keep at least one piece on
    this.parts.set(next);
    void this.router.navigate([], { relativeTo: this.route, queryParams: { ...this.catalog.linkParams(), parts: next.join(',') }, replaceUrl: true });
  }

  switchTo(product: Product): void {
    if (product.id === this.productId()) return;
    void this.router.navigate(this.catalog.link('try', product.id), { queryParams: this.catalog.linkParams(), replaceUrl: true });
  }

  setTune(key: keyof Tune, event: Event): void {
    const value = Number((event.target as HTMLInputElement).value);
    if (Number.isFinite(value)) this.tune.update(t => ({ ...t, [key]: Number(value.toFixed(4)) }));
    this.tuneJson.set('');
  }

  // Keeps the values for every design in this browser, downloads them, and shows them to copy.
  saveTuning(): void {
    const json = JSON.stringify(this.tune(), null, 2);
    saveTune(this.tune());
    this.tuneJson.set(json);
    const url = URL.createObjectURL(new Blob([json], { type: 'application/json' }));
    const link = document.createElement('a');
    link.href = url;
    link.download = 'tryon-tuning.json';
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  resetTuning(): void {
    clearTune();
    this.tune.set({ ...DEFAULT_TUNE });
    this.tuneJson.set('');
  }

  restart(): void { void this.startCamera(); }

  async flip(): Promise<void> {
    this.facing.set(this.facing() === 'user' ? 'environment' : 'user');
    this.resetMotion();
    await this.startCamera();
  }

  // Called when the route or catalog changes: picks the pieces, loads their images, and starts
  // the camera the first time. Switching designs keeps the camera running.
  private applyProduct(): void {
    if (this.catalog.state().status === 'loading') return;
    const product = this.product();
    if (!product || !this.catalog.actionEnabled('tryOn')) { ++this.run; this.imagesFor = ''; this.images = {}; this.stopCamera(); this.phase.set('missing'); return; }
    const selection = JSON.stringify([this.catalog.shopSlug(), this.catalog.storeId(), this.catalog.preview(), product.id, this.partsQuery()]);
    if (this.selectionFor !== selection) {
      this.selectionFor = selection; this.parts.set(parseParts(this.partsQuery(), product));
    } else {
      const retained = this.parts().filter(kind => product.kinds.includes(kind));
      this.parts.set(retained);
    }
    const signature = JSON.stringify([product.id, product.parts]);
    if (this.imagesFor !== signature) {
      this.imagesFor = signature; this.images = {};
      void this.loadImages(product, signature);
      this.resetMotion();
    }
    if (!this.cameraStarted || this.phase() === 'missing') { this.cameraStarted = true; void this.startCamera(); }
  }

  private async loadImages(product: Product, signature: string): Promise<void> {
    const load = (path?: string) => path ? new Promise<HTMLImageElement | undefined>(resolve => {
      const img = new Image();
      img.crossOrigin = 'anonymous'; // Public API previews need CORS for camera export.
      img.onload = () => resolve(img);
      img.onerror = () => resolve(undefined);
      img.src = this.catalog.url(path);
    }) : Promise.resolve(undefined);
    const p = product.parts;
    const [necklace, earringLeft, earringRight, tikka] = await Promise.all([load(p.necklace?.image), load(p.earringLeft?.image), load(p.earringRight?.image), load(p.tikka?.image)]);
    if (!this.destroyed && this.imagesFor === signature) this.images = { necklace, earringLeft, earringRight, tikka };
  }

  private async startCamera(): Promise<void> {
    if (this.destroyed) return;
    const run = ++this.run;
    this.stopCamera();
    this.phase.set('loading');
    this.searching.set(false);
    if (!window.isSecureContext) { this.phase.set('insecure'); return; }
    if (!navigator.mediaDevices?.getUserMedia) { this.phase.set('nocamera'); return; }
    let stream: MediaStream | null = null;
    const camera = navigator.mediaDevices.getUserMedia({ audio: false, video: { facingMode: this.facing(), width: { ideal: 1280 }, height: { ideal: 720 } } })
      .then(s => { stream = s; return s; }, (error: unknown) => { throw new CameraError(error); });
    try {
      await Promise.all([camera, this.loadTracker(run)]);
      if (run !== this.run || this.destroyed || !stream) { stopStream(stream); return; }
      this.stream = stream;
      const video = this.videoRef().nativeElement;
      video.srcObject = stream;
      await video.play();
      if (run !== this.run || this.destroyed) return;
      this.lastVideoTime = -1;
      this.lastSeenAt = performance.now();
      this.landmarks = null;
      this.resetMotion();
      this.phase.set('running');
      this.zone.runOutsideAngular(() => { this.frame = requestAnimationFrame(() => this.loop(run)); });
    } catch (error) {
      camera.then(s => { if (this.stream !== s) stopStream(s); }, () => undefined);
      if (stream !== this.stream) stopStream(stream);
      if (run !== this.run || this.destroyed) return;
      this.stopCamera();
      this.phase.set(phaseFor(error));
    }
  }

  private async loadTracker(run: number): Promise<void> {
    if (this.tracker) return;
    let tracker: LandmarkTracker;
    try { tracker = await createTracker('face', forceCpu()); } catch { throw new ModelLoadError(); }
    if (this.destroyed || run !== this.run || this.tracker) { tracker.close(); return; }
    this.tracker = tracker;
  }

  // Once per new camera frame: draw the frame, find the face in that drawn frame, then draw the
  // jewelry, so the jewelry never trails behind the face.
  private loop(run: number): void {
    if (run !== this.run || this.destroyed) return;
    const video = this.videoRef().nativeElement;
    const canvas = this.canvasRef().nativeElement;
    const context = canvas.getContext('2d');
    if (context && this.tracker && video.readyState >= 2 && video.videoWidth > 0 && video.currentTime !== this.lastVideoTime) {
      this.lastVideoTime = video.currentTime;
      const now = performance.now();
      const dt = this.lastFrameAt ? (now - this.lastFrameAt) / 1000 : 0;
      this.lastFrameAt = now;
      if (canvas.width !== video.videoWidth || canvas.height !== video.videoHeight) {
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
      }
      const mirror = this.facing() === 'user';
      context.save();
      if (mirror) { context.translate(canvas.width, 0); context.scale(-1, 1); }
      context.drawImage(video, 0, 0, canvas.width, canvas.height);
      context.restore();
      // Detect on the canvas just drawn (already mirrored), so the points belong to exactly the
      // frame on screen. Reading the video again could give a newer frame on a slow phone.
      let found: Point3[] | null = null;
      try { found = this.tracker.detect(canvas, now); } catch { found = null; }
      if (found) {
        this.lastSeenAt = now;
        this.landmarks = this.smoother.smooth(found.map(p => toPixels3(p, canvas.width, canvas.height)));
      } else if (this.landmarks && now - this.lastSeenAt > HIDE_AFTER_MS) {
        this.landmarks = null;
        this.resetMotion();
      }
      const searching = now - this.lastSeenAt > HINT_AFTER_MS;
      if (searching !== this.searching()) this.zone.run(() => this.searching.set(searching));
      const product = this.product();
      if (this.landmarks && product) this.renderer.render(context, this.landmarks, product, this.parts(), this.images, dt, this.tune());
    }
    this.frame = requestAnimationFrame(() => this.loop(run));
  }

  snapshot(): void {
    const canvas = this.canvasRef().nativeElement;
    canvas.toBlob(blob => this.zone.run(() => {
      if (!blob) return;
      this.closePhoto();
      this.photoName = `nbjewel-tryon-${new Date().toISOString().slice(0, 19).replace(/[:T]/g, '-')}.jpg`;
      this.photoBlob = blob;
      this.photoUrl.set(URL.createObjectURL(blob));
      const file = new File([blob], this.photoName, { type: 'image/jpeg' });
      this.canShare.set(typeof navigator.canShare === 'function' && navigator.canShare({ files: [file] }));
    }), 'image/jpeg', 0.92);
  }

  async share(): Promise<void> {
    if (!this.photoBlob) return;
    try { await navigator.share({ files: [new File([this.photoBlob], this.photoName, { type: 'image/jpeg' })], title: 'My NB Jewel try-on' }); }
    catch { /* the share sheet was closed */ }
  }

  closePhoto(): void {
    const url = this.photoUrl();
    if (url) URL.revokeObjectURL(url);
    this.photoUrl.set(null);
    this.photoBlob = null;
  }

  private resetMotion(): void {
    this.smoother.reset();
    this.lastFrameAt = 0;
    this.renderer.reset();
  }

  private stopCamera(): void {
    cancelAnimationFrame(this.frame);
    stopStream(this.stream);
    this.stream = null;
  }
}

// "?cpu=1" in the address forces the CPU path, for testing on a phone or browser whose GPU path
// misbehaves.
function forceCpu(): boolean {
  try { return new URLSearchParams(location.search).get('cpu') === '1'; } catch { return false; }
}

function stopStream(stream: MediaStream | null): void { stream?.getTracks().forEach(t => t.stop()); }

function phaseFor(error: unknown): Phase {
  if (error instanceof ModelLoadError) return 'modelerror';
  const name = error instanceof CameraError && error.cause instanceof DOMException ? error.cause.name : '';
  if (name === 'NotAllowedError' || name === 'SecurityError') return 'denied';
  if (name === 'NotFoundError' || name === 'OverconstrainedError') return 'nocamera';
  if (name === 'NotReadableError' || name === 'AbortError') return 'busy';
  return 'error';
}

class CameraError extends Error { constructor(override readonly cause: unknown) { super('camera'); } }
class ModelLoadError extends Error {}
