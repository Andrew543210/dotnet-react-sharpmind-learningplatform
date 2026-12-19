const images = new Set(['image/png', 'image/jpeg', 'image/webp'])
const videos = new Set(['video/mp4', 'video/webm'])
// The same limits as the server, checked before a large file is sent only to be refused.
export function uploadProblem(file: File | null, transcript: string) {
  if (!file || file.size === 0) return 'Оберіть файл.'
  if (images.has(file.type))
    return file.size > 5 * 1048576 ? 'Зображення має бути не більше 5 МіБ.' : ''
  if (!videos.has(file.type)) return 'Дозволено лише PNG, JPEG, WebP, MP4 та WebM.'
  if (file.size > 100 * 1048576) return 'Відео має бути не більше 100 МіБ.'
  return transcript.trim().length < 40
    ? 'Для відео додайте текстову версію або докладний конспект (від 40 символів).'
    : ''
}
