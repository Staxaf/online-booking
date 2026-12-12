'use client';

import { useForm } from 'react-hook-form';
import { toast } from 'sonner';

import { deleteImage, setPrimaryImage, uploadImage } from '@/actions/images';
import { HouseGallery } from '@/components/houses/house-gallery';
import { ConfirmDialog } from '@/components/shared/confirm-dialog';
import { Form, FormActions } from '@/components/shared/form';
import { FormTextField } from '@/components/shared/form-text-field';
import { useAction } from '@/components/shared/use-action';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardTitle } from '@/components/ui/card';
import type { HouseImage } from '@/lib/types';

interface PhotosManagerProps {
  houseId: number;
  images: HouseImage[];
}

/**
 * Uploading new photos, promoting one to the cover and deleting them. The first photo
 * of a house becomes the cover automatically.
 */
export function PhotosManager({ houseId, images }: PhotosManagerProps) {
  const gallery = useAction();
  const {
    register,
    handleSubmit,
    reset,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<{ file: FileList | null }>({ defaultValues: { file: null } });

  const onSubmit = handleSubmit(async ({ file }) => {
    gallery.clearError();
    const photo = file?.[0];
    if (!photo) {
      return;
    }
    const formData = new FormData();
    formData.append('file', photo);
    const result = await uploadImage(houseId, formData);
    if (result.ok) {
      reset();
      toast.success('Photo uploaded.');
    } else {
      setError('root', { type: 'server', message: result.message });
    }
  });

  function run(...args: Parameters<typeof gallery.run>) {
    clearErrors('root');
    gallery.run(...args);
  }

  return (
    <>
      <ErrorAlert>{errors.root?.message ?? gallery.error}</ErrorAlert>

      <Card>
        <CardTitle>Add a photo</CardTitle>
        <Form onSubmit={onSubmit}>
          <FormTextField
            label="Image file"
            type="file"
            accept="image/jpeg,image/png,image/webp"
            error={errors.file}
            {...register('file', {
              validate: (files) =>
                Boolean(files?.length) || 'Choose an image file first.',
            })}
          />
          <FormActions>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Uploading…' : 'Upload'}
            </Button>
          </FormActions>
        </Form>
      </Card>

      <Card>
        <CardTitle>Gallery ({images.length})</CardTitle>
        {images.length === 0 ? (
          <p className="text-muted-foreground">
            No photos yet — the house shows the placeholder icon in the catalog until you
            upload the first one.
          </p>
        ) : (
          <HouseGallery
            images={images}
            renderActions={(image) => (
              <>
                {!image.isPrimary && (
                  <Button
                    variant="secondary"
                    size="sm"
                    disabled={gallery.pending}
                    onClick={() =>
                      run(
                        () => setPrimaryImage(houseId, image.id),
                        'Cover photo changed.',
                      )
                    }
                  >
                    Make cover
                  </Button>
                )}
                <ConfirmDialog
                  title={`Delete “${image.fileName}”?`}
                  description="The photo will be removed from the gallery."
                  confirmLabel="Delete"
                  onConfirm={() =>
                    run(() => deleteImage(houseId, image.id), 'Photo deleted.')
                  }
                >
                  <Button variant="ghost" size="sm" disabled={gallery.pending}>
                    Delete
                  </Button>
                </ConfirmDialog>
              </>
            )}
          />
        )}
      </Card>
    </>
  );
}
