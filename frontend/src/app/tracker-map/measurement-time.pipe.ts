import { inject, LOCALE_ID, Pipe, type PipeTransform } from '@angular/core';

@Pipe({ name: 'measurementTime' })
export class MeasurementTimePipe implements PipeTransform {
  private readonly locale = inject(LOCALE_ID);
  private readonly formatter = new Intl.DateTimeFormat(this.locale, {
    dateStyle: 'medium',
    timeStyle: 'medium',
  });
  private readonly decimal = new Intl.NumberFormat(this.locale).formatToParts(1.1)
    .find(part => part.type === 'decimal')?.value ?? '.';

  transform(utc: string): string {
    // Read the fraction from ISO text because Date only retains milliseconds.
    const fraction = /\.(\d+)Z$/.exec(utc)?.[1];
    return this.formatter.formatToParts(new Date(utc)).map(part =>
      part.type === 'second' && fraction ? part.value + this.decimal + fraction : part.value,
    ).join('');
  }
}
