import { platformBrowserDynamic } from '@angular/platform-browser-dynamic';
import { applyMotionMode, readMotionMode } from './app/shared/utils/motion';
import { AppModule } from './app/app.module';

applyMotionMode(readMotionMode());

platformBrowserDynamic()
  .bootstrapModule(AppModule)
  .catch(err => console.error(err));
