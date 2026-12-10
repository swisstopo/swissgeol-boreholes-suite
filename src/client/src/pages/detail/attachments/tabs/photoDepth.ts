import { Photo } from "../../../../api/generated";

type PhotoDepths = Pick<Photo, "fromDepth" | "toDepth">;

export const comparePhotoDepths = (photo1: PhotoDepths, photo2: PhotoDepths): number =>
  (photo1.fromDepth ?? 0) - (photo2.fromDepth ?? 0) || (photo1.toDepth ?? 0) - (photo2.toDepth ?? 0);
