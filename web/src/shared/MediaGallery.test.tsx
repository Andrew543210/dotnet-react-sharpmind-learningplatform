import { render } from '@testing-library/react'
import { expect, it } from 'vitest'
import { MediaGallery } from './MediaGallery'

const video = {
  id: 'v1',
  title: 'Відео уроку',
  contentType: 'video/mp4',
  transcript: 'Текст',
  length: 10,
}

it('adds the captions track only to a video that has captions', () => {
  const { container, rerender } = render(<MediaGallery items={[{ ...video, hasCaptions: true }]} />)
  const track = container.querySelector('video track')
  expect(track).toHaveAttribute('src', '/api/media/v1/captions')
  expect(track).toHaveAttribute('kind', 'captions')
  rerender(<MediaGallery items={[{ ...video, hasCaptions: false }]} />)
  expect(container.querySelector('video track')).toBeNull()
})
