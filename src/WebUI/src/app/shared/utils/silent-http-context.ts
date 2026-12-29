import { HttpContext } from '@angular/common/http';
import { SKIP_ERROR_TOAST } from '../../core/interceptors/error.interceptor';

export const SILENT_HTTP_CONTEXT = new HttpContext().set(SKIP_ERROR_TOAST, true);
